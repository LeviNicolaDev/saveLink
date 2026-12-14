using System.Collections.ObjectModel;

namespace SaveLink.Core.Domain;

public sealed class VectorClock
{
    private readonly Dictionary<Guid, long> _sequenceNumbers;

    public VectorClock()
        : this(new Dictionary<Guid, long>())
    {
    }

    public VectorClock(IReadOnlyDictionary<Guid, long> sequenceNumbers)
    {
        ArgumentNullException.ThrowIfNull(sequenceNumbers);

        _sequenceNumbers = new Dictionary<Guid, long>(sequenceNumbers.Count);
        foreach (var (deviceId, sequenceNumber) in sequenceNumbers)
        {
            if (sequenceNumber < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sequenceNumbers), "Sequence numbers cannot be negative.");
            }

            _sequenceNumbers.Add(deviceId, sequenceNumber);
        }
    }

    public IReadOnlyDictionary<Guid, long> SequenceNumbers =>
        new ReadOnlyDictionary<Guid, long>(new Dictionary<Guid, long>(_sequenceNumbers));

    public long GetSequenceNumber(Guid deviceId) =>
        _sequenceNumbers.GetValueOrDefault(deviceId);

    public void Increment(Guid deviceId)
    {
        var currentSequenceNumber = GetSequenceNumber(deviceId);
        _sequenceNumbers[deviceId] = checked(currentSequenceNumber + 1);
    }

    public void Merge(VectorClock other)
    {
        ArgumentNullException.ThrowIfNull(other);

        foreach (var (deviceId, sequenceNumber) in other._sequenceNumbers.ToArray())
        {
            _sequenceNumbers[deviceId] = Math.Max(GetSequenceNumber(deviceId), sequenceNumber);
        }
    }

    public VectorClockRelation CompareTo(VectorClock other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var hasSmallerSequenceNumber = false;
        var hasLargerSequenceNumber = false;

        foreach (var deviceId in _sequenceNumbers.Keys.Concat(other._sequenceNumbers.Keys).Distinct())
        {
            var currentSequenceNumber = GetSequenceNumber(deviceId);
            var otherSequenceNumber = other.GetSequenceNumber(deviceId);

            if (currentSequenceNumber < otherSequenceNumber)
            {
                hasSmallerSequenceNumber = true;
            }
            else if (currentSequenceNumber > otherSequenceNumber)
            {
                hasLargerSequenceNumber = true;
            }

            if (hasSmallerSequenceNumber && hasLargerSequenceNumber)
            {
                return VectorClockRelation.Concurrent;
            }
        }

        if (hasSmallerSequenceNumber)
        {
            return VectorClockRelation.HappenedBefore;
        }

        return hasLargerSequenceNumber
            ? VectorClockRelation.HappenedAfter
            : VectorClockRelation.Equal;
    }
}
