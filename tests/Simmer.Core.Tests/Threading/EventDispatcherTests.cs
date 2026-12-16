using FluentAssertions;
using Simmer.Core.Tests.Fakes;
using Simmer.Core.Threading;

namespace Simmer.Core.Tests.Threading;

public class EventDispatcherTests
{
    #region InlineDispatcher Tests

    [Fact]
    public void InlineDispatcher_Post_ExecutesImmediately()
    {
        var dispatcher = new InlineDispatcher();
        var executed = false;

        dispatcher.Post(() => executed = true);

        executed.Should().BeTrue();
    }

    [Fact]
    public void InlineDispatcher_Post_ExecutesOnCallingThread()
    {
        var dispatcher = new InlineDispatcher();
        var callingThread = Environment.CurrentManagedThreadId;
        var executionThread = -1;

        dispatcher.Post(() => executionThread = Environment.CurrentManagedThreadId);

        executionThread.Should().Be(callingThread);
    }

    [Fact]
    public void InlineDispatcher_CheckAccess_AlwaysReturnsTrue()
    {
        var dispatcher = new InlineDispatcher();

        dispatcher.CheckAccess().Should().BeTrue();
    }

    [Fact]
    public void InlineDispatcher_Post_ExecutesMultipleActionsInOrder()
    {
        var dispatcher = new InlineDispatcher();
        var results = new List<int>();

        dispatcher.Post(() => results.Add(1));
        dispatcher.Post(() => results.Add(2));
        dispatcher.Post(() => results.Add(3));

        results.Should().ContainInOrder(1, 2, 3);
    }

    #endregion

    #region TestThreadDispatcher Tests

    [Fact]
    public void TestThreadDispatcher_Post_QueuesAction()
    {
        var dispatcher = new TestThreadDispatcher();
        var executed = false;

        dispatcher.Post(() => executed = true);

        executed.Should().BeFalse("action should be queued, not executed immediately");
        dispatcher.PostedCount.Should().Be(1);
    }

    [Fact]
    public void TestThreadDispatcher_DrainQueue_ExecutesQueuedActions()
    {
        var dispatcher = new TestThreadDispatcher();
        var executed = false;

        dispatcher.Post(() => executed = true);
        dispatcher.DrainQueue();

        executed.Should().BeTrue();
        dispatcher.ExecutedCount.Should().Be(1);
    }

    [Fact]
    public void TestThreadDispatcher_DrainQueue_ExecutesActionsInOrder()
    {
        var dispatcher = new TestThreadDispatcher();
        var results = new List<int>();

        dispatcher.Post(() => results.Add(1));
        dispatcher.Post(() => results.Add(2));
        dispatcher.Post(() => results.Add(3));
        dispatcher.DrainQueue();

        results.Should().ContainInOrder(1, 2, 3);
    }

    [Fact]
    public void TestThreadDispatcher_Post_RecordsCallerThreadId()
    {
        var dispatcher = new TestThreadDispatcher();
        var callingThread = Environment.CurrentManagedThreadId;

        dispatcher.Post(() => { });

        dispatcher.CallerThreadIds.Should().ContainSingle()
            .Which.Should().Be(callingThread);
    }

    [Fact]
    public void TestThreadDispatcher_CheckAccess_ReturnsFalseBeforeDrain()
    {
        var dispatcher = new TestThreadDispatcher();

        dispatcher.CheckAccess().Should().BeFalse();
    }

    [Fact]
    public void TestThreadDispatcher_CheckAccess_ReturnsTrueOnDispatcherThread()
    {
        var dispatcher = new TestThreadDispatcher();

        dispatcher.DrainQueue(); // Sets the dispatcher thread to current thread

        dispatcher.CheckAccess().Should().BeTrue();
    }

    [Fact]
    public void TestThreadDispatcher_Clear_RemovesQueuedActions()
    {
        var dispatcher = new TestThreadDispatcher();
        var executed = false;

        dispatcher.Post(() => executed = true);
        dispatcher.Clear();
        dispatcher.DrainQueue();

        executed.Should().BeFalse();
        dispatcher.PostedCount.Should().Be(0);
    }

    [Fact]
    public async Task TestThreadDispatcher_RecordsCallerFromBackgroundThread()
    {
        var dispatcher = new TestThreadDispatcher();
        var backgroundThreadId = -1;

        await Task.Run(() =>
        {
            backgroundThreadId = Environment.CurrentManagedThreadId;
            dispatcher.Post(() => { });
        });

        // Verify that whatever thread called Post is recorded correctly
        // (ThreadPool may or may not use a different thread, so we just verify recording works)
        dispatcher.CallerThreadIds.Should().ContainSingle()
            .Which.Should().Be(backgroundThreadId);
    }

    #endregion
}
