// SPDX-License-Identifier: GPL-2.0-or-later
namespace SpaceTangent.Application.Addons;

/// <summary>
/// Owns the published add-on generation and at most one previous generation that
/// partially switched consumers may still use. All calls run on the owner thread.
/// </summary>
/// <remarks>
/// A new generation is first accepted, then bound to the live consumers. A binding
/// failure keeps both generations alive; the next <see cref="Accept"/> requires a
/// successful <see cref="Repair"/> first, so failures cannot build a chain of retained
/// generations. Retirement runs exactly once per generation, including on close.
/// </remarks>
public sealed class AddonPublication<T> where T : class
{
    private readonly Action<T, T?> _retire;
    private bool _closed;

    /// <param name="retire">Releases a generation that is no longer published. The second
    /// argument is the generation that stays published, or null when closing, so shared
    /// resources can be kept.</param>
    public AddonPublication(Action<T, T?> retire) => _retire = retire;

    public T? Current { get; private set; }
    public T? Retiring { get; private set; }
    public bool BindingPending { get; private set; }

    /// <summary>Publishes the first generation, whose consumers bind as they are created.</summary>
    public void Start(T generation)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        if (Current is not null) throw new InvalidOperationException("A generation is already published.");
        Current = generation;
    }

    /// <summary>Makes <paramref name="next"/> current and keeps the previous generation until
    /// binding succeeds. Accepting the current generation again changes nothing.</summary>
    public void Accept(T next)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        if (BindingPending) throw new InvalidOperationException("Repair the pending binding before accepting another generation.");
        if (ReferenceEquals(next, Current)) return;
        Retiring = Current;
        Current = next;
        BindingPending = true;
    }

    /// <summary>Binds consumers to the current generation and then retires the previous one.
    /// An exception from <paramref name="bind"/> propagates and leaves both generations alive.</summary>
    public void Bind(Action bind)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        bind();
        BindingPending = false;
        RetirePrevious();
    }

    /// <summary>Retries a failed binding; does nothing when no binding is pending.</summary>
    public void Repair(Action bind)
    {
        if (BindingPending) Bind(bind);
    }

    /// <summary>Retires every generation. Later calls do nothing.</summary>
    public void Close()
    {
        if (_closed) return;
        _closed = true;
        T? current = Current, previous = Retiring;
        Current = Retiring = null;
        BindingPending = false;
        if (current is not null) _retire(current, null);
        if (previous is not null) _retire(previous, null);
    }

    private void RetirePrevious()
    {
        T? previous = Retiring;
        Retiring = null;
        if (previous is not null) _retire(previous, Current);
    }
}
