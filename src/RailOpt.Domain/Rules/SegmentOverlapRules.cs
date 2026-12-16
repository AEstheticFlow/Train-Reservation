namespace RailOpt.Domain.Rules;

public static class SegmentOverlapRules
{
    public static void ValidateSegment(int startSequence, int endSequence)
    {
        if (startSequence <= 0)
            throw new DomainException("Start sequence must be positive.");
        if (endSequence <= startSequence)
            throw new DomainException("Destination sequence must be greater than source sequence.");
    }

    /// <summary>
    /// Checks whether two half-open intervals [startA, endA) and [startB, endB) overlap.
    /// </summary>
    public static bool IntervalsOverlap(int startA, int endA, int startB, int endB)
    {
        return startA < endB && startB < endA;
    }
}
