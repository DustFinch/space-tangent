# SPDX-License-Identifier: GPL-2.0-or-later
"""Acceptance must observe the child's exit and image, not only a success message."""
import importlib.util
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('replay_capture_probe', Path(__file__).with_name('replay_capture_probe.py'))
probe = importlib.util.module_from_spec(spec)
spec.loader.exec_module(probe)


class ReplayCaptureAcceptanceTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory(prefix='replay acceptance ')
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name)

    def log(self, text):
        (self.root / 'engine.log').write_text(text, encoding='utf-8')

    def test_refusal_needs_exact_marker_and_exit_one(self):
        self.log(probe.REFUSAL)
        self.assertEqual('passed', probe.validate('empty-final-path', self.root, 1)['status'])
        for code in (0, 124):
            with self.subTest(code=code), self.assertRaises(ValueError):
                probe.validate('empty-final-path', self.root, code)
        self.log('Replay complete')
        with self.assertRaises(ValueError): probe.validate('empty-final-path', self.root, 1)

    def test_late_engine_error_invalidates_the_expected_refusal(self):
        for error in ('ERROR: failure', 'SCRIPT ERROR: failure', 'SHADER ERROR: failure'):
            self.log(probe.REFUSAL + '\n' + error)
            with self.subTest(error=error), self.assertRaises(ValueError):
                probe.validate('empty-final-path', self.root, 1)

    def test_successful_replay_must_actually_write_a_png(self):
        self.log('Replay complete · 2 frames')
        with self.assertRaises(OSError): probe.validate('valid-final-path', self.root, 0)
        (self.root / 'final.png').write_bytes(b'wrong image')
        with self.assertRaises(ValueError): probe.validate('valid-final-path', self.root, 0)
        (self.root / 'final.png').write_bytes(b'\x89PNG\r\n\x1a\ncontrol fixture')
        self.assertEqual('passed', probe.validate('valid-final-path', self.root, 0)['status'])


if __name__ == '__main__':
    unittest.main()
