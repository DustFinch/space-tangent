// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Application.Addons;
using Xunit;

namespace SpaceTangent.Application.Tests;

public sealed class AddonPublicationTests
{
    private sealed record Generation(string Name);

    private static (AddonPublication<Generation> Publication, List<string> Retired) Create()
    {
        var retired = new List<string>();
        return (new((generation, successor) => retired.Add($"{generation.Name}->{successor?.Name ?? "none"}")), retired);
    }

    [Fact]
    public void SuccessfulBindingRetiresThePreviousGenerationWithItsSuccessor()
    {
        var (publication, retired) = Create();
        Generation first = new("a"), second = new("b");
        publication.Start(first);
        publication.Accept(second);
        Assert.Same(second, publication.Current);
        Assert.Same(first, publication.Retiring);
        Assert.True(publication.BindingPending);
        Assert.Empty(retired);
        int binds = 0;
        publication.Bind(() => binds++);
        Assert.Equal(1, binds);
        Assert.False(publication.BindingPending);
        Assert.Null(publication.Retiring);
        Assert.Equal(["a->b"], retired);
    }

    [Fact]
    public void FailedBindingKeepsBothGenerationsAndRejectsAnotherUntilRepaired()
    {
        var (publication, retired) = Create();
        Generation first = new("a"), second = new("b"), third = new("c");
        publication.Start(first);
        publication.Accept(second);
        Assert.Throws<InvalidDataException>(() => publication.Bind(() => throw new InvalidDataException("view 1")));
        Assert.Same(second, publication.Current);
        Assert.Same(first, publication.Retiring);
        Assert.True(publication.BindingPending);
        Assert.Throws<InvalidOperationException>(() => publication.Accept(third));
        Assert.Throws<InvalidDataException>(() => publication.Repair(() => throw new InvalidDataException("again")));
        Assert.Same(first, publication.Retiring);
        Assert.Empty(retired);

        publication.Repair(() => { });
        Assert.Equal(["a->b"], retired);
        publication.Accept(third);
        publication.Bind(() => { });
        Assert.Equal(["a->b", "b->c"], retired);
    }

    [Fact]
    public void RepairWithoutAPendingBindingDoesNotBind()
    {
        var (publication, _) = Create();
        publication.Start(new("a"));
        publication.Repair(() => throw new InvalidOperationException("must not run"));
        Assert.False(publication.BindingPending);
    }

    [Fact]
    public void AcceptingTheCurrentGenerationChangesNothing()
    {
        var (publication, retired) = Create();
        Generation first = new("a");
        publication.Start(first);
        publication.Accept(first);
        Assert.False(publication.BindingPending);
        Assert.Null(publication.Retiring);
        Assert.Empty(retired);
    }

    [Fact]
    public void CloseRetiresCurrentAndPendingGenerationsOnce()
    {
        var (publication, retired) = Create();
        publication.Start(new("a"));
        publication.Accept(new("b"));
        Assert.Throws<InvalidDataException>(() => publication.Bind(() => throw new InvalidDataException("view 0")));
        publication.Close();
        publication.Close();
        Assert.Equal(["b->none", "a->none"], retired);
        Assert.Null(publication.Current);
        Assert.Null(publication.Retiring);
        Assert.Throws<ObjectDisposedException>(() => publication.Accept(new("c")));
        Assert.Throws<ObjectDisposedException>(() => publication.Bind(() => { }));
    }

    [Fact]
    public void StartPublishesOnlyOnce()
    {
        var (publication, _) = Create();
        publication.Start(new("a"));
        Assert.Throws<InvalidOperationException>(() => publication.Start(new("b")));
    }
}
