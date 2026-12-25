using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace PlanetGen.Core.Internal;

/// <summary>
/// Chunked parallel loops for the per-region passes.
///
/// Every stage parallelised through here writes only to element <c>i</c> of its outputs and reads
/// only from inputs that are not being written in the same pass, so results are bit-identical
/// regardless of how the work is scheduled. Order-dependent stages -- the randomised flood fills
/// and the drainage priority queue -- deliberately stay sequential.
/// </summary>
public static class Work
{
    /// <summary>Below this many items the thread hand-off costs more than it saves.</summary>
    private const int ParallelThreshold = 8192;

    /// <summary>Runs <paramref name="body"/> over [start, end) ranges covering 0..count.</summary>
    public static void ForRanges(int count, Action<int, int> body)
    {
        if (count <= 0) return;

        if (count < ParallelThreshold || Environment.ProcessorCount < 2)
        {
            body(0, count);
            return;
        }

        if (_first) Helpers.Value.Run(count, Math.Max(1, count / (4 * Environment.ProcessorCount)), body);
        else Parallel.ForEach(Partitioner.Create(0, count), range => body(range.Item1, range.Item2));
    }

    /// <summary>Runs <paramref name="body"/> for 0..count, each of which is work enough to hand to another thread.</summary>
    public static void For(int count, Action<int> body)
    {
        if (!_first || count < 2) { Parallel.For(0, count, body); return; }
        Helpers.Value.Run(count, Math.Max(1, count / (8 * Environment.ProcessorCount)), (from, to) =>
        {
            for (int i = from; i < to; i++) body(i);
        });
    }

    [ThreadStatic] private static bool _first;
    private static readonly Lazy<Crew> Helpers = new(() => new Crew(Math.Max(1, Environment.ProcessorCount / 2 - 1)));

    /// <summary>
    /// For the thread of a window, which somebody is looking at: from now on it goes before the others, and
    /// its loops in here have helpers of their own. <see cref="Parallel"/> shares its threads with everything
    /// else, and does not return until one of them has been free for a moment, even when all of the work is
    /// done. While a planet is being planned that takes seconds.
    /// </summary>
    public static void PutThisThreadFirst()
    {
        _first = true;
        Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
        // To go first is not enough: the graphics driver does its part on threads of its own, which are nothing special.
        // With a city being built on every processor there is, they had to wait for their turn, and one picture in
        // twenty came late. Half of the processors build it as fast, two of them being one core for the most part.
        int half = Math.Max(2, Environment.ProcessorCount / 2);
        ThreadPool.GetMinThreads(out _, out int fewest);
        ThreadPool.GetMaxThreads(out int most, out int ports);
        ThreadPool.SetMinThreads(half, fewest);
        // It sets out with a thread for each processor, and keeps them. A ceiling sends the others home; for good it
        // would be a danger, since those who wait for one another may need one more.
        if (ThreadPool.SetMaxThreads(half, ports)) ThreadPool.SetMaxThreads(most, ports);
        _ = Porter.Only;
    }

    /// <summary>
    /// Starts something that takes a while on a thread of its own, without holding up the caller. Whoever starts a
    /// thread is made to wait until it runs, and with every processor at work that took a tenth of a second: a frozen
    /// picture for a window that wanted to know about some deer.
    /// </summary>
    public static Task<T> Aside<T>(Func<T> job, CancellationToken stop = default)
        => Task.Factory.StartNew(job, stop, TaskCreationOptions.HideScheduler, Porter.Only);

    /// <inheritdoc cref="Aside{T}(Func{T}, CancellationToken)"/>
    public static Task Aside(Action job, CancellationToken stop = default)
        => Task.Factory.StartNew(job, stop, TaskCreationOptions.HideScheduler, Porter.Only);

    /// <summary>
    /// Somebody on a thread of their own who does one job after another for a thread that must not wait: it hands one
    /// over, goes on, and looks in later. One at a time, and never one while the last is still being done.
    /// </summary>
    public sealed class Mate
    {
        private readonly AutoResetEvent _call = new(false);
        private Action? _job;
        private volatile bool _busy;
        private volatile Exception? _fault;
        private bool _hired;

        /// <summary>Whether the last job is still being done.</summary>
        public bool Busy => _busy;

        /// <summary>Hands over a job. What went wrong with the one before comes out here.</summary>
        public void Do(Action job)
        {
            if (_busy) throw new InvalidOperationException("Still at the last one.");
            if (_fault is { } fault) { _fault = null; ExceptionDispatchInfo.Throw(fault); }
            (_job, _busy) = (job, true);
            if (!_hired) { _hired = true; _ = Aside(Serve); }
            _call.Set();
        }

        private void Serve()
        {
            while (true)
            {
                _call.WaitOne();
                try { _job!(); }
                catch (Exception e) { _fault = e; }
                _busy = false;
            }
        }
    }

    /// <summary>Has one thread that starts all the others.</summary>
    private sealed class Porter : TaskScheduler
    {
        public static readonly Porter Only = new();
        private readonly BlockingCollection<Task> _jobs = new();

        private Porter()
        {
            new Thread(() =>
            {
                foreach (Task job in _jobs.GetConsumingEnumerable())
                    new Thread(() => TryExecuteTask(job)) { IsBackground = true, Name = "Aside" }.Start();
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Porter" }.Start();
        }

        protected override void QueueTask(Task task) => _jobs.Add(task);
        protected override bool TryExecuteTaskInline(Task task, bool queued) => false;
        protected override IEnumerable<Task> GetScheduledTasks() => _jobs.ToArray();
    }

    /// <summary>Threads that wait for the loops of one other thread, and do nothing else.</summary>
    private sealed class Crew
    {
        private readonly SemaphoreSlim _call = new(0);
        private readonly int _size;
        private volatile Loop? _loop;

        public Crew(int size)
        {
            _size = size;
            for (int i = 0; i < size; i++)
                new Thread(() => { while (true) { _call.Wait(); _loop?.Help(); } })
                { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Window helper" }.Start();
        }

        public void Run(int count, int step, Action<int, int> body)
        {
            // A loop inside a loop: everybody has something to do already.
            if (_loop != null) { body(0, count); return; }
            var loop = new Loop(count, step, body);
            _loop = loop;
            _call.Release(Math.Min(_size, (count - 1) / step));
            loop.Help();
            loop.Over.Wait();
            _loop = null;
            if (loop.Fault is { } fault) ExceptionDispatchInfo.Throw(fault);
        }
    }

    private sealed class Loop(int count, int step, Action<int, int> body)
    {
        private int _next, _done;
        private Exception? _fault;

        public ManualResetEventSlim Over { get; } = new();
        public Exception? Fault => _fault;

        /// <summary>Does pieces of the loop until none is left. Those of others may not be finished then.</summary>
        public void Help()
        {
            while (Volatile.Read(ref _next) < count)
            {
                int from = Interlocked.Add(ref _next, step) - step;
                if (from >= count) return;
                int to = Math.Min(from + step, count);
                try { if (_fault == null) body(from, to); }
                catch (Exception e) { Interlocked.CompareExchange(ref _fault, e, null); }
                if (Interlocked.Add(ref _done, to - from) == count) Over.Set();
            }
        }
    }
}
