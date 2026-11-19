using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Рисует портрет NPC: из текстуры берётся только первый кадр.</summary>
    internal static class PortraitDraw
    {
        private const int MaxFrame = 64;
        private const int MinPortrait = 24;

        // Вердикты по текстурам запоминаются: GetData для одной и той же картинки не повторяется.
        private static readonly Dictionary<Texture2D, bool> Verdicts = new Dictionary<Texture2D, bool>();
        private static readonly Dictionary<Texture2D, bool> Transparency = new Dictionary<Texture2D, bool>();

        /// <summary>Сбрасывает кеши текстур при загрузке другого сохранения.</summary>
        public static void ClearCache()
        {
            Verdicts.Clear();
            Transparency.Clear();
        }

        /// <summary>Причина, по которой вместо портрета рисуется буква; null — портрет годится.</summary>
        public static string GetFallbackReason(Texture2D portrait)
        {
            if (portrait == null) return "no portrait texture";

            string size = $"{portrait.Width}x{portrait.Height}";
            if (portrait.Width < MinPortrait || portrait.Height < MinPortrait)
                return $"texture {size}, minimum is {MinPortrait}";

            return IsUsable(portrait) ? null : $"flat placeholder {size}";
        }

        /// <summary>Годится ли текстура как портрет или это заглушка мода.</summary>
        public static bool IsUsable(Texture2D portrait)
        {
            if (portrait == null) return false;
            if (portrait.Width < MinPortrait || portrait.Height < MinPortrait) return false;
            if (Verdicts.TryGetValue(portrait, out bool cached)) return cached;

            bool usable = !IsFlat(portrait);
            Verdicts[portrait] = usable;
            return usable;
        }

        /// <summary>Заглушка модов — один непрозрачный цвет; у портрета есть прозрачный фон.</summary>
        private static bool IsFlat(Texture2D portrait)
        {
            try
            {
                var data = new Color[portrait.Width * portrait.Height];
                portrait.GetData(data);

                // Прозрачные пиксели — признак настоящего портрета, а не цветного квадрата.
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i].A == 0) return false;
                }

                Color first = data[0];
                for (int i = 1; i < data.Length; i++)
                {
                    if (data[i] != first) return false;
                }
                return true;
            }
            catch
            {
                // Текстура недоступна для чтения — считаем её настоящим портретом.
                return false;
            }
        }

        /// <summary>Есть ли в портрете прозрачные пиксели: у непрозрачных нужна рамка, иначе квадрат сливается со строкой.</summary>
        public static bool HasTransparency(Texture2D portrait)
        {
            if (portrait == null) return true;
            if (Transparency.TryGetValue(portrait, out bool cached)) return cached;

            bool transparent = true;

            try
            {
                var data = new Color[portrait.Width * portrait.Height];
                portrait.GetData(data);

                transparent = false;
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i].A != 0) continue;
                    transparent = true;
                    break;
                }
            }
            catch
            {
                // Текстура недоступна для чтения — рамку не добавляем.
            }

            Transparency[portrait] = transparent;
            return transparent;
        }

        /// <summary>Рисует первый кадр портрета в dest. У модов текстура бывает полосой из нескольких кадров анимации.</summary>
        public static void Draw(SpriteBatch b, Texture2D portrait, Rectangle dest)
        {
            if (b == null || portrait == null) return;
            if (dest.Width <= 0 || dest.Height <= 0) return;

            // Кадр портрета — квадрат до 64 px; остальное в текстуре — другие кадры серии.
            int frameW = Math.Min(MaxFrame, portrait.Width);
            int frameH = Math.Min(MaxFrame, portrait.Height);
            if (frameW <= 0 || frameH <= 0) return;

            b.Draw(portrait, dest, new Rectangle(0, 0, frameW, frameH), Color.White);
        }
    }

    /// <summary>Берёт лицо NPC из его игрового спрайта по официальному mug shot.</summary>
    internal static class NpcFaceDraw
    {
        /// <summary>Возвращает текстуру спрайта и полный mug shot; false — спрайт недоступен.</summary>
        public static bool TryGet(NPC npc, out Texture2D texture, out Rectangle source)
        {
            texture = null;
            source = default;

            var sprite = npc?.Sprite;
            if (sprite?.Texture == null) return false;

            Rectangle mug;
            try
            {
                mug = npc.getMugShotSourceRect();
            }
            catch
            {
                return false;
            }

            if (mug.Width <= 0 || mug.Height <= 0) return false;

            // Весь mug shot: обрезка до квадрата съедала голову у части модовых NPC.
            int x = Math.Max(0, mug.X);
            int y = Math.Max(0, mug.Y);
            int width = Math.Min(mug.Width, sprite.Texture.Width - x);
            int height = Math.Min(mug.Height, sprite.Texture.Height - y);
            if (width <= 0 || height <= 0) return false;

            source = new Rectangle(x, y, width, height);

            texture = sprite.Texture;
            return true;
        }

        /// <summary>Рисует mug shot в квадратную рамку без обрезки, с сохранением пропорций.</summary>
        public static void Draw(SpriteBatch b, Texture2D texture, Rectangle source, Rectangle dest)
        {
            if (b == null || texture == null) return;
            if (source.Width <= 0 || source.Height <= 0) return;
            if (dest.Width <= 0 || dest.Height <= 0) return;

            float scale = Math.Min(dest.Width / (float)source.Width,
                                   dest.Height / (float)source.Height);
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            var fitted = new Rectangle(dest.X + (dest.Width - width) / 2,
                                       dest.Y + (dest.Height - height) / 2,
                                       width, height);

            b.Draw(texture, fitted, source, Color.White);
        }
    }

    /// <summary>Выбирает аватар NPC: игровое лицо или обычный портрет.</summary>
    internal static class NpcAvatarDraw
    {
        /// <summary>Рисует выбранный аватар; false — ни лица, ни портрета нет.</summary>
        public static bool TryDraw(SpriteBatch b, NPC npc, Texture2D portrait,
            Rectangle dest, bool preferPortrait)
        {
            if (preferPortrait && PortraitDraw.IsUsable(portrait))
            {
                PortraitDraw.Draw(b, portrait, dest);
                return true;
            }

            if (NpcFaceDraw.TryGet(npc, out Texture2D faceTexture, out Rectangle faceSource))
            {
                NpcFaceDraw.Draw(b, faceTexture, faceSource, dest);
                return true;
            }

            if (PortraitDraw.IsUsable(portrait))
            {
                PortraitDraw.Draw(b, portrait, dest);
                return true;
            }

            return false;
        }
    }
}
