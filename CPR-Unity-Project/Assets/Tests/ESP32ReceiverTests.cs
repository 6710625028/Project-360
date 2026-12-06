using NUnit.Framework;

public class ESP32ReceiverTests
{
    double offset, last;

    [SetUp]
    public void Reset() { offset = double.NaN; last = double.NaN; }

    float Map(double boardSec, float now) => ESP32Receiver.MapBoardTime(boardSec, now, ref offset, ref last);

    [Test]
    public void BurstOfPackets_KeepsTheirBoardSpacing()
    {
        Map(100.00, 10.00f);                                  // on time
        // 0.30 s of packets arrive together at Unity time 10.40
        Assert.AreEqual(10.10f, Map(100.10, 10.40f), 0.001f);
        Assert.AreEqual(10.40f, Map(100.40, 10.40f), 0.001f);
    }

    [Test]
    public void BurstAfterLongStall_KeepsItsSpacing()
    {
        Map(100.0, 10.0f);
        // Wi-Fi stalls 1.5 s, then 10 packets 0.1 s apart arrive at once
        for (int i = 1; i <= 10; i++)
            Assert.AreEqual(10.0f + i * 0.1f, Map(100.0 + i * 0.1, 11.5f), 0.001f);
    }

    [Test]
    public void LessDelayedPacket_TightensTheOffset()
    {
        Map(100.0, 10.2f);                                    // first packet was 0.2 s late
        Assert.AreEqual(11.0f, Map(101.0, 11.0f), 0.001f);
        Assert.AreEqual(11.5f, Map(101.5, 11.5f), 0.001f);
    }

    [Test]
    public void BoardReboot_RestartsTheClock()
    {
        Map(500.0, 10f);
        Assert.AreEqual(20f, Map(0.5, 20f), 0.001f);
    }
}
