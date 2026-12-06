using System.Collections.Generic;
using NUnit.Framework;

public class ThingsBoardBridgeTests
{
    [Test]
    public void LargeBacklog_IsSplitIntoRequestsTheServerAccepts()
    {
        var buffer = new List<ThingsBoardBridge.TelemetrySample>();
        for (int i = 0; i < 46; i++) buffer.Add(new ThingsBoardBridge.TelemetrySample { ts = i });

        var first = ThingsBoardBridge.TakeBatch(buffer, ThingsBoardBridge.MaxSamplesPerRequest);
        var second = ThingsBoardBridge.TakeBatch(buffer, ThingsBoardBridge.MaxSamplesPerRequest);

        var third = ThingsBoardBridge.TakeBatch(buffer, ThingsBoardBridge.MaxSamplesPerRequest);

        Assert.LessOrEqual(ThingsBoardBridge.MaxSamplesPerRequest, 25, "More than 25 samples (100 values) gets HTTP 500 from ThingsBoard Cloud.");
        Assert.AreEqual(46, first.Count + second.Count + third.Count, "Nothing is dropped.");
        Assert.AreEqual(0, buffer.Count);
        Assert.AreEqual((long)first.Count, second[0].ts, "Samples stay in order across requests.");
    }
}
