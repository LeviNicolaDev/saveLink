namespace SaveLink.Core.Domain;

public enum VectorClockRelation
{
    Concurrent,
    HappenedBefore,
    HappenedAfter,
    Equal
}
