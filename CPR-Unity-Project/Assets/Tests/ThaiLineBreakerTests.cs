using NUnit.Framework;

/// <summary>
/// TextMeshPro has no Thai word list, so it wraps Thai text in the middle of words.
/// ThaiLineBreaker inserts a zero-width space (U+200B) between Thai words so lines break only there.
/// </summary>
public class ThaiLineBreakerTests
{
    const string Z = "​";

    [Test]
    public void SplitsKnownWords()
    {
        Assert.AreEqual("ผ่าน" + Z + "แต่" + Z + "ยัง" + Z + "ปรับ" + Z + "ได้" + Z + "อีก",
            ThaiLineBreaker.Insert("ผ่านแต่ยังปรับได้อีก"));
    }

    [Test]
    public void PrefersTheLongestWord()
    {
        // "หน้าอก" is one word, not "หน้า" + "อก"; "ต่อไป" is one word, not "ต่อ" + "ไป"
        Assert.AreEqual("กด" + Z + "หน้าอก", ThaiLineBreaker.Insert("กดหน้าอก"));
        Assert.AreEqual("ขั้น" + Z + "ต่อไป", ThaiLineBreaker.Insert("ขั้นต่อไป"));
    }

    [Test]
    public void LeavesSpacesDigitsAndLatinAlone()
    {
        Assert.AreEqual("กด" + Z + "ลึก 5 ซม. CPR", ThaiLineBreaker.Insert("กดลึก 5 ซม. CPR"));
    }

    [Test]
    public void LeavesRichTextTagsAlone()
    {
        Assert.AreEqual("<color=#4ADE80>ตั้ง" + Z + "ศูนย์" + Z + "แล้ว</color>",
            ThaiLineBreaker.Insert("<color=#4ADE80>ตั้งศูนย์แล้ว</color>"));
    }

    [Test]
    public void KeepsUnknownThaiTogether()
    {
        // "ฟฬฮ" is not a word and contains none: never split inside it
        Assert.AreEqual("กด" + Z + "ฟฬฮ", ThaiLineBreaker.Insert("กดฟฬฮ"));
    }

    [Test]
    public void RunningTwiceChangesNothing()
    {
        string once = ThaiLineBreaker.Insert("มองปุ่มถัดไปค้างไว้");
        Assert.AreEqual(once, ThaiLineBreaker.Insert(once));
    }

    [Test]
    public void EmptyAndNullAreSafe()
    {
        Assert.AreEqual("", ThaiLineBreaker.Insert(""));
        Assert.IsNull(ThaiLineBreaker.Insert(null));
    }
}
