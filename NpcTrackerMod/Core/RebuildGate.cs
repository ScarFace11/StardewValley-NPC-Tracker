using System;

namespace NpcTrackerMod.Core
{
    /// <summary>Пересборка по ключу: сборка идёт только при смене ключа, а не каждый кадр.</summary>
    internal sealed class RebuildGate
    {
        private string _builtKey;
        private string _failedKey;

        /// <summary>true — ключ новый и не помечен как неудачный, значит нужна сборка.</summary>
        public bool NeedsRebuild(string key) =>
            !string.Equals(key, _builtKey, StringComparison.Ordinal)
            && !string.Equals(key, _failedKey, StringComparison.Ordinal);

        /// <summary>Запоминает собранный ключ; неудачный ключ сбрасывается.</summary>
        public void MarkBuilt(string key)
        {
            _builtKey = key;
            _failedKey = null;
        }

        /// <summary>Неудачный ключ не повторяется до смены данных или сброса.</summary>
        public void MarkFailed(string key) => _failedKey = key;

        /// <summary>Забывает обе сборки: следующая проверка снова попросит сборку.</summary>
        public void Reset()
        {
            _builtKey = null;
            _failedKey = null;
        }
    }
}
