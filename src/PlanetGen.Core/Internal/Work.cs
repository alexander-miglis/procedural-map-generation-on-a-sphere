using System.Collections.Concurrent;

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

        Parallel.ForEach(Partitioner.Create(0, count), range => body(range.Item1, range.Item2));
    }
}
