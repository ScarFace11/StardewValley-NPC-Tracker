using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// RemoveComments — посимвольный разбор, а не регулярка: содержимое строковых
    /// значений неприкосновенно. Висячие запятые по-прежнему не удаляются — это
    /// отдельное ограничение, не связанное с комментариями.
    /// </summary>
    public class JsonUtilsKnownLimitationTests
    {
        [Fact]
        public void RemoveComments_DoubleSlashInsideString_IsKept()
        {
            const string json = "{\"path\": \"a//b\"}";

            Assert.Equal(json, JsonUtils.RemoveComments(json));
        }

        [Fact]
        public void RemoveComments_BlockCommentMarkersInsideString_AreKept()
        {
            const string json = "{\"note\": \"a /* not a comment */ b\"}";

            Assert.Equal(json, JsonUtils.RemoveComments(json));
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
