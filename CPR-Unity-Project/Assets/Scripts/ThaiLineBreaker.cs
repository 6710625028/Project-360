using System.Collections.Generic;
using System.Text;
using TMPro;

/// <summary>
/// TextMeshPro wraps Thai in the middle of words (Thai has no spaces between words).
/// This inserts a zero-width space (U+200B) between Thai words, which TMP treats as a break point.
/// Attach to a text with <c>text.textPreprocessor = ThaiLineBreaker.Instance</c>.
/// Words are matched longest-first against the list below; Thai the list does not know stays in one piece.
/// shortcut: fixed word list, add new words here when new Thai text wraps badly.
/// </summary>
public sealed class ThaiLineBreaker : ITextPreprocessor
{
    public static readonly ThaiLineBreaker Instance = new ThaiLineBreaker();
    const char Zwsp = '​';

    static readonly string[] WordList =
    {
        // steps, buttons, labels
        "พบ", "เหตุ", "ตรวจ", "การ", "หายใจ", "โทร", "กด", "หน้าอก", "สรุป", "ผล", "สรุปผล", "ขั้น", "ขั้นที่",
        "ถัดไป", "เริ่ม", "ใหม่", "เริ่มใหม่", "จบ", "ฝึก", "ตั้ง", "ศูนย์", "แล้ว", "แคป", "ภาพ", "อัด", "วิดีโอ",
        "ปุ่ม", "หัว", "จอ", "มี", "ทดสอบ", "โหมด", "คะแนน", "รวม", "จาก", "นาที", "วินาที", "ครั้ง", "ซม",
        "ความ", "ลึก", "ความลึก", "จังหวะ", "ปล่อย", "คืน", "ตัว", "สุด", "เวลา", "จริง", "จำนวน", "ที่", "ใช้",
        "เกิน", "หยุด", "ถูก", "ต้อง", "ถูกต้อง", "คลื่น", "ช่วง", "เป้าหมาย", "พอดี", "ครบ", "ดี", "ต่อเนื่อง",
        // feedback
        "ช้า", "เร็ว", "ไป", "ขึ้น", "ลง", "ตื้น", "เบา", "ยก", "มือ", "ให้", "ซ้อม", "พร้อม", "พยายาม",
        "อีก", "นิด", "หน่อย", "ถึง", "มาก", "นี้", "ไว้", "รักษา", "อย่า", "วาง", "กลาง", "เลย", "ได้",
        "ทุก", "ทำ", "ผ่าน", "แต่", "ยัง", "ปรับ", "ลอง", "ไม่", "กว่า",
        // instructions
        "คุณ", "คน", "ล้ม", "หมดสติ", "อยู่", "พื้น", "ใน", "ออฟฟิศ", "ดู", "ปลอดภัย", "ความปลอดภัย",
        "รอบ", "รอบตัว", "ก่อน", "เข้า", "ช่วย", "ตบ", "ไหล่", "และ", "เรียก", "เสียง", "ดัง", "เสียงดัง",
        "ว่า", "ขยับ", "หรือ", "ภายใน", "ผู้ป่วย", "ทันที", "ขอ", "หา", "เครื่อง", "มอง", "ค้าง", "ชี้",
        "แล้ว", "จีบ", "นิ้ว", "เพื่อ", "ต่อ", "ต่อไป", "ด้วย", "หนึ่ง", "ตอบสนอง", "เดิน", "ไหม", "เมื่อ",
        // criteria page
        "เกณฑ์", "ประเมิน", "คุณภาพ", "มาตรฐาน", "น้ำหนัก", "จะ", "สัดส่วน", "กลับ", "สู่", "ระดับ", "เลือด",
        "ไหล", "หัวใจ", "เต็มที่", "สม่ำเสมอ", "ตลอด", "โดย", "ชะงัก", "หยุดชะงัก", "หัก", "ละ", "เดียว",
        "การใช้งาน", "ใช้งาน", "ระยะ", "ยุบ", "กระดูก", "เลือก", "สลับ", "แบบ", "ขณะ", "รัน",
    };

    static readonly HashSet<string> Words = new HashSet<string>(WordList);
    static readonly int LongestWord = Longest();

    static int Longest()
    {
        int n = 0;
        foreach (var w in WordList) if (w.Length > n) n = w.Length;
        return n;
    }

    public string PreprocessText(string text) => Insert(text);

    public static string Insert(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length + 16);
        int i = 0;
        bool lastWasThai = false; // the previous token was Thai and ended right before i
        while (i < text.Length)
        {
            if (!IsThai(text[i]))
            {
                sb.Append(text[i++]);
                lastWasThai = false;
                continue;
            }
            int len = MatchAt(text, i);
            if (len == 0)
            {
                // Unknown Thai: keep it in one piece up to the next known word or non-Thai character.
                len = 1;
                while (i + len < text.Length && IsThai(text[i + len]) && MatchAt(text, i + len) == 0) len++;
            }
            if (lastWasThai) sb.Append(Zwsp);
            sb.Append(text, i, len);
            i += len;
            lastWasThai = true;
        }
        return sb.ToString();
    }

    // Length of the longest known word starting at i, or 0. A word may not end before a Thai mark
    // (vowel sign or tone mark), which belongs to the previous consonant.
    static int MatchAt(string text, int i)
    {
        for (int len = System.Math.Min(LongestWord, text.Length - i); len > 0; len--)
        {
            if (!Words.Contains(text.Substring(i, len))) continue;
            if (i + len < text.Length && IsCombining(text[i + len])) continue;
            return len;
        }
        return 0;
    }

    static bool IsThai(char c) => c >= '฀' && c <= '๿';

    // Thai characters that attach to the character before them and can never start a word.
    static bool IsCombining(char c) =>
        c == 'ั' || (c >= 'ิ' && c <= 'ฺ') || (c >= '็' && c <= '๎') || c == 'ะ' || c == 'า' || c == 'ำ' || c == 'ๅ';
}
