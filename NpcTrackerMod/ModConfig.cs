using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using NpcTrackerMod.Core;
using StardewModdingAPI;

namespace NpcTrackerMod
{
    /// <summary>Конфигурация мода, сохраняемая в config.json.</summary>
    public class ModConfig
    {
        /// <summary>Клавиша открытия меню трекера.</summary>
        public SButton MenuKey { get; set; } = SButton.G;

        /// <summary>Клавиша отладочного вывода варпов.</summary>
        public SButton DebugKey { get; set; } = SButton.Z;

        /// <summary>Клавиша выбора/снятия NPC при наведении на тайл маршрута.</summary>
        public SButton SelectNpcKey { get; set; } = SButton.MouseMiddle;

        // ── Внешний вид ───────────────────────────────────────────────────────────

        /// <summary>Цвет тайлов маршрута NPC. Допустимые значения: именованные (Green, Blue, Red, …) или HEX-строка "#RRGGBB".</summary>
        public string RouteColor { get; set; } = "Green";

        /// <summary>Цвет тайла текущей позиции NPC. Допустимые значения: именованные (Green, Blue, Red, …) или HEX-строка "#RRGGBB".</summary>
        public string PositionColor { get; set; } = "Blue";

        /// <summary>Индекс последней открытой вкладки меню (0–3).</summary>
        public int LastActiveTab { get; set; } = 0;

#if DEBUG
        /// <summary>Писать в лог замеры времени отрисовки и построения маршрутов (только DEBUG).</summary>
        public bool PerfDiagnostics { get; set; } = false;
#endif

        /// <summary>Показывать фестивальные расписания в глобальном маршруте и шагах в любой день; выключено — только в день фестиваля.</summary>
        public bool FestivalRoutesGlobal { get; set; } = true;

        /// <summary>Показывать маршруты NPC на игровой карте в GameMenu.</summary>
        public bool ShowMapRoutes { get; set; } = true;

        /// <summary>Красить все маршруты на карте одним цветом RouteColor вместо цветов по NPC.</summary>
        public bool MapRoutesSingleColor { get; set; } = false;

        /// <summary>Ручной сдвиг маршрутов на карте по X в пикселях: 0 — как считает игра.</summary>
        public int MapRouteOffsetX { get; set; } = 0;

        /// <summary>Ручной сдвиг маршрутов на карте по Y в пикселях: 0 — как считает игра.</summary>
        public int MapRouteOffsetY { get; set; } = 0;

        /// <summary>Оформление маршрута по NPC: "unique" — свой цвет, "hidden" — не рисовать; без записи — по умолчанию.</summary>
        public Dictionary<string, string> NpcRouteStyles { get; set; }
            = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Версия оформления маршрутов: кеши мира и карты пересобираются только при смене.</summary>
        public int NpcRouteStylesVersion { get; private set; }

        /// <summary>Сообщает, что оформление маршрута изменилось.</summary>
        public void NotifyRouteStylesChanged() => NpcRouteStylesVersion++;

        /// <summary>Рисовать аватары игровыми лицами из спрайта; по умолчанию — обычные портреты.</summary>
        public bool ShowGameFaces { get; set; } = false;

        /// <summary>Показывать у края экрана головы и стрелки к NPC или входу в их локацию.</summary>
        public bool ShowNpcCompass { get; set; } = true;

        /// <summary>Показывать на компасе только выбранных NPC; выключено — всех жителей.</summary>
        public bool NpcCompassSelectedOnly { get; set; } = true;

        /// <summary>Рисовать клетки маршрута поверх мира; по умолчанию клетки лежат на полу под NPC и передним планом.</summary>
        public bool DrawRoutesOnTop { get; set; } = false;

        /// <summary>Помечать красным места, где дневной маршрут обрывается без перехода между локациями (отладка расписаний).</summary>
        public bool DebugRouteBreaks { get; set; } = false;

        /// <summary>Кэшировать дневные и глобальные маршруты; включать только после профилирования.</summary>
        public bool EnableRouteCache { get; set; } = false;

        /// <summary>Показывать внутренние имена локаций и ID модов в диагностическом режиме.</summary>
        public bool ShowTechnicalNames { get; set; } = false;

        // ── Фильтры вкладки NPC ────────────────────────────────────────────────────

        /// <summary>Показывать только жителей, доступных в текущей локации.</summary>
        public bool NpcAvailableOnly { get; set; }

        /// <summary>Скрывать жителей без маршрута; по умолчанию выключено.</summary>
        public bool NpcHideNoRoute { get; set; }

#if DEBUG
        /// <summary>Показывать только проблемных NPC (только DEBUG).</summary>
        public bool NpcOnlyIssues { get; set; }
#endif

        /// <summary>Режим сортировки списка NPC: индекс в `NpcTableModel.SortKeys`.</summary>
        public int NpcSortMode { get; set; }

        // ── Уведомления ───────────────────────────────────────────────────────────

        /// <summary>Шаги порога: совпадают с шагом игрового времени в 10 минут.</summary>
        public static readonly int[] AlertMinuteSteps = { 30, 60, 90, 120 };

        /// <summary>Сводит ручное значение порога к ближайшему шагу.</summary>
        public static int NearestAlertMinutes(int minutes) =>
            AlertLimits.Nearest(minutes, AlertMinuteSteps);

        /// <summary>За сколько игровых минут предупреждать об уходе NPC.</summary>
        public int DepartureAlertMinutes { get; set; } = 30;

        /// <summary>Не показывать HUD-уведомления об уходе.</summary>
        public bool QuietMode { get; set; } = false;

        /// <summary>NPC, для которых уведомления об уходе отключены.</summary>
        public List<string> DepartureAlertMutedNpcs { get; set; } = new List<string>();

        /// <summary>Личный порог уведомлений по NPC: нет записи — действует общий.</summary>
        public Dictionary<string, int> NpcAlertMinutes { get; set; } = new Dictionary<string, int>();

        /// <summary>Порог предупреждения для NPC: личный в диапазоне 30–120, иначе общий.</summary>
        public int AlertMinutesFor(string npcName) =>
            AlertLimits.Resolve(
                !string.IsNullOrEmpty(npcName) && NpcAlertMinutes != null
                && NpcAlertMinutes.TryGetValue(npcName, out int minutes)
                    ? minutes : 0,
                DepartureAlertMinutes);

        /// <summary>Сводит пороги из config.json к 30–120; записи ≤ 0 удаляются. Возвращает число исправленных.</summary>
        public int NormalizeAlertMinutes()
        {
            if (NpcAlertMinutes == null) return 0;

            int changed = 0;
            foreach (string key in new List<string>(NpcAlertMinutes.Keys))
            {
                int value = NpcAlertMinutes[key];
                if (value <= 0)
                {
                    NpcAlertMinutes.Remove(key);
                    changed++;
                    continue;
                }

                int clamped = AlertLimits.Clamp(value);
                if (clamped == value) continue;

                NpcAlertMinutes[key] = clamped;
                changed++;
            }

            return changed;
        }

        /// <summary>Уведомления об уходе выключены для этого NPC.</summary>
        public bool IsAlertMuted(string npcName) =>
            !string.IsNullOrEmpty(npcName) && DepartureAlertMutedNpcs != null
            && DepartureAlertMutedNpcs.Contains(npcName);

        // ── Утилиты ───────────────────────────────────────────────────────────────

        /// <summary>Восстанавливает значения по умолчанию (кнопка сброса в настройках).</summary>
        public void ResetToDefaults()
        {
            MenuKey      = SButton.G;
            DebugKey     = SButton.Z;
            SelectNpcKey = SButton.MouseMiddle;
            RouteColor    = "Green";
            PositionColor = "Blue";
            FestivalRoutesGlobal = true;
            ShowMapRoutes = true;
            MapRoutesSingleColor = false;
            MapRouteOffsetX = 0;
            MapRouteOffsetY = 0;
            NpcRouteStyles?.Clear();
            NpcRouteStylesVersion++;
            ShowGameFaces = false;
            ShowNpcCompass = true;
            NpcCompassSelectedOnly = true;
            DrawRoutesOnTop = false;
            DebugRouteBreaks = false;
            EnableRouteCache = false;
            ShowTechnicalNames = false;
            NpcAvailableOnly = false;
            NpcHideNoRoute = false;
            NpcSortMode = 0;
#if DEBUG
            NpcOnlyIssues = false;
#endif
#if DEBUG
            PerfDiagnostics = false;
#endif
            DepartureAlertMinutes = 30;
            QuietMode = false;
            DepartureAlertMutedNpcs?.Clear();
            NpcAlertMinutes?.Clear();
        }

        /// <summary>Преобразует строку цвета в XNA Color. Поддерживаются именованные цвета и HEX-строка "#RRGGBB". При неверном значении возвращает .</summary>
        public static Color ParseColor(string name, Color fallback)
        {
            string value = (name ?? string.Empty).Trim();

            switch (value.ToLowerInvariant())
            {
                case "green":  return Color.Green;
                case "blue":   return Color.Blue;
                case "red":    return Color.Red;
                case "yellow": return Color.Yellow;
                case "orange": return Color.Orange;
                case "purple": return Color.Purple;
                case "white":  return Color.White;
                case "cyan":   return Color.Cyan;
                case "pink":   return Color.Pink;
            }

            if (value.Length == 7 && value[0] == '#')
            {
                try
                {
                    int r = Convert.ToInt32(value.Substring(1, 2), 16);
                    int g = Convert.ToInt32(value.Substring(3, 2), 16);
                    int b = Convert.ToInt32(value.Substring(5, 2), 16);
                    return new Color(r, g, b);
                }
                catch { /* не HEX — ниже fallback */ }
            }

            return fallback;
        }
    }
}