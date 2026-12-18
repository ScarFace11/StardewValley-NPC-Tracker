using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Кусок составного ключа: строка не должна сливаться с соседним полем.</summary>
    public class KeyTextTests
    {
        [Fact]
        public void Format_KeepsNullAndEmptyApart()
        {
            Assert.NotEqual(KeyText.Format(null), KeyText.Format(string.Empty));
            Assert.Equal("0:", KeyText.Format(string.Empty));
            Assert.Equal("-", KeyText.Format(null));
        }

        [Fact]
        public void Format_EncodesThePipeInsideTheValue()
        {
            string left = KeyText.Format("a|b") + "|" + KeyText.Format("c");
            string right = KeyText.Format("a") + "|" + KeyText.Format("b|c");

            Assert.NotEqual(left, right);
        }

        [Fact]
        public void Format_KeepsANameThatLooksLikeAPrefixApart()
        {
            Assert.NotEqual(KeyText.Format("1:Abigail"), KeyText.Format("Abigail"));
            Assert.NotEqual(KeyText.Format("1"), KeyText.Format("1:x"));
        }

        [Fact]
        public void Format_IsStableForTheSameValue()
        {
            Assert.Equal(KeyText.Format("Abigail"), KeyText.Format("Abigail"));
            Assert.Equal("7:Abigail", KeyText.Format("Abigail"));
        }
    }
}
