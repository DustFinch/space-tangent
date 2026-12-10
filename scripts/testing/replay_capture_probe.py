# SPDX-License-Identifier: GPL-2.0-or-later
"""Exercise final replay screenshots through native Windows argv on an inactive desktop."""
import argparse
import base64
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys


REFUSAL = 'Startup recording: A capture path must be a valid filesystem path.'
MARKER = 'SpaceTangent replay capture path probe passed'


def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def validate(name, directory, returncode):
    log = (directory / 'engine.log').read_text(encoding='utf-8-sig')
    if re.search(r'(?m)^\s*ERROR:|SCRIPT ERROR|SHADER ERROR', log):
        raise ValueError(f'{name}: unexpected engine error.')
    expected = 1 if name == 'empty-final-path' else 0
    marker = REFUSAL if name == 'empty-final-path' else 'Replay complete'
    if returncode != expected or marker not in log:
        raise ValueError(f'{name}: expected exit {expected} and {marker!r}; got {returncode}.')
    capture = directory / 'final.png'
    if name == 'valid-final-path':
        with capture.open('rb') as stream:
            if stream.read(8) != b'\x89PNG\r\n\x1a\n':
                raise ValueError('The successful replay did not write a PNG.')
    elif capture.exists():
        raise ValueError('The rejected path produced a screenshot.')
    result = {'name': name, 'status': 'passed', 'exitCode': returncode,
              'marker': marker, 'errorLines': 0, 'logSha256': digest(directory / 'engine.log')}
    if capture.exists():
        result['capture'] = {'bytes': capture.stat().st_size, 'sha256': digest(capture)}
    return result


def run(engine, project, profile_path, recording, output, timeout):
    if os.name != 'nt':
        raise ValueError('The rendered replay probe requires an inactive Windows desktop.')
    pwsh = shutil.which('pwsh')
    if not pwsh:
        raise ValueError('PowerShell 7 is required for inactive desktop isolation.')
    # Godot's console executable forwards to a GUI child on Windows. Own the
    # actual engine process so the isolation timeout also bounds a failed app.
    if engine.name.endswith('_console.exe'):
        native = engine.with_name(engine.name[:-len('_console.exe')] + '.exe')
        if not native.is_file():
            raise ValueError('The native Godot executable beside its console wrapper is required.')
        engine = native
    checkout = Path(__file__).resolve().parents[2]
    verifier = checkout / 'deps/space-tangent-core/scripts/testing/data_profile.py'
    subprocess.run([sys.executable, str(verifier), 'verify', str(profile_path)], check=True)
    profile = json.loads(profile_path.read_text(encoding='utf-8-sig'))
    env = {key: value for key, value in os.environ.items() if not key.upper().startswith('SPACETANGENT_')}
    for key, binding in profile['bindings'].items():
        env[key] = os.pathsep.join(item['path'] for item in binding['paths']) if binding['kind'] == 'path-list' else binding['path']
    if output.exists():
        raise ValueError('Use a fresh replay probe output directory.')
    if not (project / '.godot/mono/temp/bin/Debug/SpaceTangent.Godot.dll').is_file():
        raise ValueError('Build and import the Godot Debug project before this probe.')
    # Match the coverage runner's editor lock. A second process must not rewrite
    # the loaded assemblies while native child applications execute them.
    import msvcrt
    lock = (project / '.godot/coverage.lock').open('a+b')
    try:
        if lock.tell() == 0:
            lock.write(b'\0'); lock.flush()
        lock.seek(0)
        msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        return run_locked(engine, project, recording, output, timeout, pwsh, checkout, env)
    finally:
        lock.close()


def run_locked(engine, project, recording, output, timeout, pwsh, checkout, env):
    output.mkdir(parents=True, exist_ok=False)
    source_hash = digest(recording)
    state = {'status': 'running', 'startedUtc': datetime.now(timezone.utc).isoformat(),
             'isolatedDesktop': True, 'recording': str(recording), 'recordingSha256': source_hash,
             'engine': str(engine), 'engineSha256': digest(engine), 'runs': []}
    try:
        for name in ('empty-final-path', 'valid-final-path'):
            directory = output / name; directory.mkdir()
            child_env = env | {key: str(directory / value) for key, value in {
                'SPACETANGENT_SETTINGS_PATH': 'settings.txt', 'SPACETANGENT_ADDONS_SETTINGS_PATH': 'addons.json',
                'SPACETANGENT_BOOKMARKS_PATH': 'bookmarks.json', 'SPACETANGENT_OBSERVER_PLACES_PATH': 'places.json',
                'SPACETANGENT_STARTUP_WORKSPACE': 'absent-startup.stscene'}.items()}
            child_env['SPACETANGENT_HIPS_OFFLINE'] = '1'
            capture = '' if name == 'empty-final-path' else str(directory / 'final.png')
            args = ['--path', str(project), '--audio-driver', 'Dummy', '--resolution', '1600x900',
                    '--rendering-method', 'gl_compatibility', '--rendering-driver', 'opengl3',
                    '--log-file', str(directory / 'engine.log'), '--', '--startup-replay', str(recording),
                    '--startup-screenshot', capture, '--startup-exit']
            # list2cmdline preserves a genuine empty argv element as "". The
            # generic coverage runner deliberately refuses such user arguments.
            payload = base64.b64encode(subprocess.list2cmdline(args).encode('utf-8')).decode('ascii')
            command = [pwsh, '-NoProfile', '-File', str(checkout / 'scripts/testing/run-isolated.ps1'),
                       '-Executable', str(engine), '-ArgumentsBase64', payload, '-WorkingDirectory', str(project),
                       '-Log', str(directory / 'stdout.log'), '-TimeoutSeconds', str(timeout)]
            process = subprocess.Popen(command, env=child_env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                       creationflags=subprocess.CREATE_NO_WINDOW)
            try:
                stdout, _ = process.communicate(timeout=timeout + 30)
            except subprocess.TimeoutExpired:
                subprocess.run(['taskkill', '/PID', str(process.pid), '/T', '/F'], capture_output=True, check=False)
                process.communicate()
                raise TimeoutError('The owned isolation runner exceeded its shutdown bound.')
            (directory / 'runner.log').write_bytes(stdout)
            try:
                row = validate(name, directory, process.returncode)
            except (OSError, ValueError) as error:
                row = {'name': name, 'status': 'failed', 'exitCode': process.returncode, 'error': str(error)}
            state['runs'].append(row)
            (output / 'status.json').write_text(json.dumps(state, indent=2) + '\n', encoding='utf-8')
        if digest(recording) != source_hash:
            raise ValueError('The replay input changed during the probe.')
        if any(row['status'] != 'passed' for row in state['runs']):
            raise ValueError('Replay capture acceptance failed; see both case logs.')
        state['status'] = 'passed'
    except Exception as error:
        state['status'] = 'failed'; state['error'] = str(error)
        raise
    finally:
        state['finishedUtc'] = datetime.now(timezone.utc).isoformat()
        (output / 'status.json').write_text(json.dumps(state, indent=2) + '\n', encoding='utf-8')
    print(MARKER)
    return state


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('engine', 'project', 'profile', 'recording', 'output'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--timeout', type=int, default=60)
    args = parser.parse_args()
    if not 10 <= args.timeout <= 300:
        parser.error('The per-case native timeout must be between 10 and 300 seconds.')
    try:
        run(args.engine.resolve(strict=True), args.project.resolve(strict=True), args.profile.resolve(strict=True),
            args.recording.resolve(strict=True), args.output.resolve(), args.timeout)
    except (OSError, ValueError, TimeoutError, subprocess.SubprocessError) as error:
        parser.exit(1, str(error) + '\n')


if __name__ == '__main__':
    main()
