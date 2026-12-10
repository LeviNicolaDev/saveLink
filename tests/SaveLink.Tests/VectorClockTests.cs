using SaveLink.Core.Domain;

namespace SaveLink.Tests;

public sealed class VectorClockTests
{
    [Fact]
    public void Increment_AdvancesOnlySpecifiedDevice()
    {
        var firstDeviceId = Guid.NewGuid();
        var secondDeviceId = Guid.NewGuid();
        var clock = new VectorClock();

        clock.Increment(firstDeviceId);
        clock.Increment(firstDeviceId);
        clock.Increment(secondDeviceId);

        Assert.Equal(2, clock.GetSequenceNumber(firstDeviceId));
        Assert.Equal(1, clock.GetSequenceNumber(secondDeviceId));
    }

    [Fact]
    public void Merge_TakesMaximumSequenceNumberForEachDevice()
    {
        var firstDeviceId = Guid.NewGuid();
        var secondDeviceId = Guid.NewGuid();
        var localClock = new VectorClock(new Dictionary<Guid, long>
        {
            [firstDeviceId] = 2,
            [secondDeviceId] = 4
        });
        var remoteClock = new VectorClock(new Dictionary<Guid, long>
        {
            [firstDeviceId] = 5,
            [secondDeviceId] = 1
        });

        localClock.Merge(remoteClock);

        Assert.Equal(5, localClock.GetSequenceNumber(firstDeviceId));
        Assert.Equal(4, localClock.GetSequenceNumber(secondDeviceId));
        Assert.Equal(5, remoteClock.GetSequenceNumber(firstDeviceId));
        Assert.Equal(1, remoteClock.GetSequenceNumber(secondDeviceId));
    }

    [Theory]
    [InlineData(1, 0, VectorClockRelation.HappenedAfter)]
    [InlineData(0, 1, VectorClockRelation.HappenedBefore)]
    [InlineData(1, 1, VectorClockRelation.Equal)]
    public void CompareTo_WithSingleDevice_ReturnsCausalRelation(
        long localSequenceNumber,
        long remoteSequenceNumber,
        VectorClockRelation expectedRelation)
    {
        var deviceId = Guid.NewGuid();
        var localClock = new VectorClock(new Dictionary<Guid, long> { [deviceId] = localSequenceNumber });
        var remoteClock = new VectorClock(new Dictionary<Guid, long> { [deviceId] = remoteSequenceNumber });

        var relation = localClock.CompareTo(remoteClock);

        Assert.Equal(expectedRelation, relation);
    }

    [Fact]
    public void CompareTo_WithIndependentChanges_ReturnsConcurrent()
    {
        var firstDeviceId = Guid.NewGuid();
        var secondDeviceId = Guid.NewGuid();
        var localClock = new VectorClock(new Dictionary<Guid, long> { [firstDeviceId] = 1 });
        var remoteClock = new VectorClock(new Dictionary<Guid, long> { [secondDeviceId] = 1 });

        var relation = localClock.CompareTo(remoteClock);

        Assert.Equal(VectorClockRelation.Concurrent, relation);
    }

    [Fact]
    public void SequenceNumbers_ReturnsSnapshotThatCannotMutateClock()
    {
        var deviceId = Guid.NewGuid();
        var clock = new VectorClock(new Dictionary<Guid, long> { [deviceId] = 3 });
        var snapshot = clock.SequenceNumbers;

        clock.Increment(deviceId);

        Assert.Equal(3, snapshot[deviceId]);
        Assert.Equal(4, clock.GetSequenceNumber(deviceId));
    }
}
