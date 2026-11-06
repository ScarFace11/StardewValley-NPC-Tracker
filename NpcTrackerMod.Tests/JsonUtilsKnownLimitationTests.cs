using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// RemoveComments — регулярка, а не парсер, поэтому внутри строковых значений
    /// она может срезать лишнее. Поведение зафиксировано в «Известных ограничениях»;
    /// тесты с суффиксом _KnownLimitation не дают «починить» его случайно.
    /// </summary>
    public class JsonUtilsKnownLimitationTests
    {
        [Fact]
        public void RemoveComments_DoubleSlashInsideString_KnownLimitation()
        {
            const string json = "{\"path\": \"a//b\"}";

            string cleaned = JsonUtils.RemoveComments(json);

            Assert.NotEqual(json, cleaned);
            Assert.DoesNotContain("a//b", cleaned);
        }

        [Fact]
        public void RemoveComments_BlockCommentMarkersInsideString_KnownLimitation()
        {
            const string json = "{\"note\": \"a /* not a comment */ b\"}";

            string cleaned = JsonUtils.RemoveComments(json);

            Assert.DoesNotContain("/*", cleaned);
            Assert.DoesNotContain("not a comment", cleaned);
        }

        [Fact]
        public void RemoveComments_TrailingComma_IsNotRemoved_KnownLimitation()
        {
            const string json = "{\"a\": 1,}";

            string cleaned = JsonUtils.RemoveComments(json);

            Assert.Equal(json, cleaned);
        }

        [Fact]
        public void RemoveComments_UrlWithPort_IsNotTreatedAsComment()
        {
            const string json = "{\"url\": \"https://example.com:8080/a\"}";

            string cleaned = JsonUtils.RemoveComments(json);

            Assert.Equal(json, cleaned);
        }

        [Fact]
        public void RemoveComments_UnicodeText_IsPreserved()
        {
            const string json = "{\"имя\": \"Абигейл\"} // комментарий";

            string cleaned = JsonUtils.RemoveComments(json);

            Assert.Contains("Абигейл", cleaned);
            Assert.DoesNotContain("комментарий", cleaned);
        }
    }
}
