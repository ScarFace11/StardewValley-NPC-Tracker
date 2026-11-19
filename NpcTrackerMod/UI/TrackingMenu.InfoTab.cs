using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewModdingAPI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Scheduling;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Инфо»: текущее состояние мира, статистика NPC, источники.</summary>
    public partial class TrackingMenu
    {
        private int INFO_ROW_H       => UiMetrics.InfoRowH;
        private int INFO_HEADER_H    => UiMetrics.InfoHeaderH;
        private const int INFO_LABEL_W     = 250;
        private int INFO_GAP_H       => UiMetrics.InfoGapH;
        private const int INFO_SCROLL_W    = 12;
        private int INFO_SCROLL_STEP => Math.Max(48, UiMetrics.SmallLineH * 2);

        private int  _infoScroll;
        private bool _infoScrollbarDragging;
        private int  _infoContentHeight;

        private int InfoContentTop    => BY + Math.Max(44, PAD * 2);
        private int InfoContentBottom => BY + BoxH - PAD;
        private int InfoVisibleHeight => Math.Max(1, InfoContentBottom - InfoContentTop);
        private int MaxInfoScroll     => Math.Max(0, _infoContentHeight - InfoVisibleHeight);

        private readonly struct InfoRow
        {
            public readonly string Label;
            public readonly string Value;
            public readonly int    Height;
            public readonly bool   Header;
            public readonly bool   Text;

            public InfoRow(string label, string value, int height,
                bool header = false, bool text = false)
            {
                Label  = label;
                Value  = value;
                Height = height;
                Header = header;
                Text   = text;
            }
        }

        /// <summary>Высота всего текста Info: нужна и для отрисовки, и для фокуса геймпада.</summary>
        private int MeasureInfoContent()
        {
            int height = 0;
            foreach (var row in BuildInfoRows())
                height += row.Height;
            return height;
        }

        private void DrawInfoTab(SpriteBatch b)
        {
            var rows = BuildInfoRows();

            _infoContentHeight = 0;
            foreach (var row in rows)
                _infoContentHeight += row.Height;

            _infoScroll = MathHelper.Clamp(_infoScroll, 0, MaxInfoScroll);

            int x      = BX + PAD + 6;
            int top    = InfoContentTop;
            int bottom = InfoContentBottom;
            bool scrollable = MaxInfoScroll > 0;
            int right  = BX + BoxW - PAD - (scrollable ? INFO_SCROLL_W + 14 : 4);
            int y      = top - _infoScroll;

            foreach (var row in rows)
            {
                // Строка рисуется только целиком внутри области контента.
                if (y >= top && y + row.Height <= bottom)
                    DrawInfoRow(b, row, x, y, right);

                y += row.Height;
            }

            if (scrollable)
                DrawInfoScrollbar(b);
        }

        private void DrawInfoRow(SpriteBatch b, InfoRow row, int x, int y, int right)
        {
            if (row.Header)
            {
                DrawInfoHeader(b, row.Label, x, y, right - x);
                return;
            }

            if (row.Text)
            {
                UiText.Draw(b, Game1.smallFont, row.Value ?? string.Empty,
                    new Rectangle(x, y, right - x, row.Height),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full, 0f);
                return;
            }

            if (row.Label == null) return;

            int rowY = y;
            float measured = Game1.smallFont.MeasureString(row.Label + ":").X + 12f;
            float maxLabel = Math.Min(INFO_LABEL_W, Math.Max(80f, (right - x) * 0.65f));
            float labelWidth = Math.Min(maxLabel, Math.Max(80f, measured));
            DrawKV(b, row.Label, row.Value ?? string.Empty, x, ref rowY, right, labelWidth);
        }

        /// <summary>Заголовок Info без плашки: нативный крупный шрифт, жирный и чуть выше обычного текста.</summary>
        private void DrawInfoHeader(SpriteBatch b, string label, int x, int y, int width)
        {
            if (width <= 1) return;

            string shown = UiText.Fit(Game1.dialogueFont, label, width - 1);
            var size = Game1.dialogueFont.MeasureString(shown);
            float textY = y + (INFO_HEADER_H - size.Y) / 2f;
            var pos = new Vector2(x, (int)Math.Round(textY));

            // Второй проход на 1 px даёт пиксельное утолщение без изменения шрифта.
            b.DrawString(Game1.dialogueFont, shown, pos, UiColors.Wood,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
            b.DrawString(Game1.dialogueFont, shown, pos + new Vector2(1f, 0f), UiColors.Wood,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);

            var bounds = new Rectangle(x, y, width, INFO_HEADER_H);
            if (shown != label && bounds.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = label;
        }

        private List<InfoRow> BuildInfoRows()
        {
            var rows = new List<InfoRow>
            {
                new InfoRow(T("info.currentState"), null, INFO_HEADER_H, header: true)
            };

            if (Context.IsWorldReady)
            {
                rows.Add(new InfoRow(T("info.date"), DisplayText.Date(), INFO_ROW_H));

                string location = Game1.currentLocation?.Name;
                rows.Add(new InfoRow(T("info.location"),
                    string.IsNullOrEmpty(location) ? "—" : DisplayLocationName(location), INFO_ROW_H));

                rows.Add(new InfoRow(T("info.weather"), WeatherLabel(), INFO_ROW_H));
            }
            else
            {
                rows.Add(new InfoRow(null, T("info.worldNotReady"), INFO_ROW_H, text: true));
            }

            rows.Add(new InfoRow(null, null, INFO_GAP_H));

            rows.Add(new InfoRow(T("info.routeStatus"), null, INFO_HEADER_H, header: true));
            if (_registry.BuildStatus.IsRunning)
                rows.Add(new InfoRow(T("info.routeStatus.current"), RouteStatusLabel(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.notifications"), NotificationsLabel(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.meeting"), MeetingLabel(), INFO_ROW_H));

            int partial = _registry.PartialScheduleCount;
            if (partial > 0)
                rows.Add(new InfoRow(T("info.routeStatus.partial"),
                    partial.ToString(), INFO_ROW_H));

            int unknown = _registry.UnknownScheduleCount;
            if (unknown > 0)
                rows.Add(new InfoRow(T("info.routeStatus.unknown"),
                    unknown.ToString(), INFO_ROW_H));

            string lastError = _registry.BuildStatus.LastError;
            if (!string.IsNullOrEmpty(lastError))
                rows.Add(new InfoRow(T("info.routeStatus.lastError"),
                    lastError, INFO_ROW_H));

            rows.Add(new InfoRow(null, null, INFO_GAP_H));

            rows.Add(new InfoRow(T("info.health"), null, INFO_HEADER_H, header: true));
            rows.Add(new InfoRow(T("info.health.exact"),
                _registry.ExactRouteCount.ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.health.approx"),
                _registry.ApproximatePaths.Count.ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.health.conditions"),
                _registry.CountIssue(NpcScheduleIssue.ConditionUnverified).ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.health.tokens"),
                _registry.CountIssue(NpcScheduleIssue.TokenSkipped).ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.health.errors"),
                _registry.CountIssue(NpcScheduleIssue.BuildError).ToString(), INFO_ROW_H));

#if DEBUG
            rows.Add(new InfoRow(null, null, INFO_GAP_H));
            AddDiagnosticRows(rows);
#endif

            rows.Add(new InfoRow(null, null, INFO_GAP_H));

            // В одиночной игре сети нет: этот блок нужен только хосту и фарм-хэнду.
            if (Context.IsMultiplayer)
            {
                rows.Add(new InfoRow(T("info.network"), null, INFO_HEADER_H, header: true));
                rows.Add(new InfoRow(T("info.network.routes"), SyncStateLabel(CurrentSyncState()), INFO_ROW_H));
                rows.Add(new InfoRow(null, null, INFO_GAP_H));
            }
            rows.Add(new InfoRow(T("info.npcStats"), null, INFO_HEADER_H, header: true));
            rows.Add(new InfoRow(T("info.tracked"),
                _registry.TotalNpcList.Count.ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.inLocation"),
                (Game1.currentLocation?.characters.Count ?? 0).ToString(), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.selected"),
                _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0
                    ? _state.SelectedNpcNames.Count.ToString()
                    : T("info.noneSelected"), INFO_ROW_H));

            if (_state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0)
            {
                rows.Add(new InfoRow(null, null, 6));
                foreach (var sn in _state.SelectedNpcNames.OrderBy(n => n))
                    rows.Add(new InfoRow(null, "  " + sn, INFO_ROW_H, text: true));
            }

            rows.Add(new InfoRow(null, null, INFO_GAP_H));
            rows.Add(new InfoRow(T("info.bySource"), null, INFO_HEADER_H, header: true));

            // Пересчитываем группировку только при изменении состава источников, а не каждый кадр.
            if (_sourceGroupCache == null || _sourceGroupCacheVersion != _registry.ModSourceVersion)
            {
                _sourceGroupCache = BuildSourceGroups();
                _sourceGroupCacheVersion = _registry.ModSourceVersion;
            }

            if (_sourceGroupCache.Count == 0)
            {
                rows.Add(new InfoRow(null, T("info.noData"), INFO_ROW_H, text: true));
            }
            else
            {
                foreach (var group in _sourceGroupCache)
                {
                    rows.Add(new InfoRow(group.Item1,
                        T("info.sourceCount", new { count = group.Item2 }), INFO_ROW_H));
                }
            }

            rows.Add(new InfoRow(null, null, INFO_GAP_H));
            rows.Add(new InfoRow(T("info.tip"), null, INFO_HEADER_H, header: true));

            foreach (string line in T("info.tipText").Replace("\r", "").Split('\n'))
                rows.Add(new InfoRow(null, line, INFO_ROW_H, text: true));

            return rows;
        }

        private RouteSyncState CurrentSyncState() =>
            _syncState?.Invoke() ?? RouteSyncState.Singleplayer;

        private string WeatherLabel()
        {
            string weather = Game1.isLightning ? "stormy"
                : Game1.isSnowing ? "snowy"
                : Game1.isRaining ? "rainy"
                : Game1.isDebrisWeather ? "windy"
                : "sunny";
            return DisplayText.Weather(weather, _i18n);
        }

        private string NotificationsLabel()
        {
            if (_config.QuietMode) return T("info.notifications.quiet");

            int muted = _config.DepartureAlertMutedNpcs?.Count ?? 0;
            string label = T("info.notifications.on", new
            {
                minutes = _config.DepartureAlertMinutes
            });

            return muted > 0
                ? label + " · " + T("info.notifications.muted", new { count = muted })
                : label;
        }

        /// <summary>Ближайшая остановка выбранного NPC в текущей локации.</summary>
        private string MeetingLabel()
        {
            string npcName = _state.CurrentNpcName ?? _state.SelectedNpcNames.FirstOrDefault();
            string location = Game1.currentLocation?.Name;
            if (string.IsNullOrEmpty(npcName) || string.IsNullOrEmpty(location)
                || !DepartureAlert.TryGetMeeting(_registry.Store, npcName, location,
                    Game1.timeOfDay, out var meeting))
                return T("info.meeting.none");

            string time = DisplayText.Time(meeting.Time);
            string direction = string.IsNullOrEmpty(meeting.Direction)
                ? null
                : DisplayText.Location(meeting.Direction, _i18n);

            if (meeting.HereNow)
                return direction == null
                    ? T("info.meeting.hereUntil", new { time, minutes = meeting.MinutesLeft })
                    : T("info.meeting.here", new { time, minutes = meeting.MinutesLeft, direction });

            return direction == null
                ? T("info.meeting.arrives", new { time, minutes = meeting.MinutesLeft })
                : T("info.meeting.arrivesThen", new { time, minutes = meeting.MinutesLeft, direction });
        }

#if DEBUG
        /// <summary>Карточка причины выбора патча; доступна только в Debug-сборке.</summary>
        private void AddDiagnosticRows(List<InfoRow> rows)
        {
            rows.Add(new InfoRow(T("info.diagnostic"), null, INFO_HEADER_H, header: true));

            string npcName = _state.CurrentNpcName ?? _state.SelectedNpcNames.FirstOrDefault();
            if (string.IsNullOrEmpty(npcName))
            {
                rows.Add(new InfoRow(null, T("info.diagnostic.noNpc"), INFO_ROW_H, text: true));
                return;
            }

            rows.Add(new InfoRow(T("info.diagnostic.npc"), npcName, INFO_ROW_H));

            var diagnostic = _registry.GetDiagnostic(npcName);
            if (diagnostic == null)
            {
                rows.Add(new InfoRow(null, T("info.diagnostic.noData"), INFO_ROW_H, text: true));
            }
            else
            {
                rows.Add(new InfoRow(T("info.diagnostic.activeKey"),
                    ValueOrDash(diagnostic.ActiveKey), INFO_ROW_H));
                rows.Add(new InfoRow(T("info.diagnostic.file"),
                    ShortFileName(diagnostic.FilePath), INFO_ROW_H));
                rows.Add(new InfoRow(T("info.diagnostic.patch"),
                    diagnostic.PatchIndex > 0
                        ? $"#{diagnostic.PatchIndex} · {ValueOrDash(diagnostic.PatchKey)}"
                        : ValueOrDash(diagnostic.PatchKey), INFO_ROW_H));
                rows.Add(new InfoRow(T("info.diagnostic.when"),
                    $"{diagnostic.Verdict} · {ValueOrDash(diagnostic.WhenText)}", INFO_ROW_H));
                rows.Add(new InfoRow(T("info.diagnostic.tokens"),
                    diagnostic.UnresolvedTokens.Count == 0
                        ? T("info.diagnostic.none")
                        : string.Join(", ", diagnostic.UnresolvedTokens), INFO_ROW_H));
                rows.Add(new InfoRow(T("info.diagnostic.skipped"),
                    diagnostic.AllPatchesSkipped ? T("info.diagnostic.yes") : T("info.diagnostic.no"),
                    INFO_ROW_H));
            }

            string issues = _npcTable.DescribeIssue(npcName);
            rows.Add(new InfoRow(T("info.diagnostic.issues"),
                string.IsNullOrEmpty(issues) ? T("info.diagnostic.none") : issues, INFO_ROW_H));
            rows.Add(new InfoRow(T("info.diagnostic.error"),
                _registry.BuildStatus.LastErrorNpc == npcName
                    ? ValueOrDash(_registry.BuildStatus.LastError)
                    : T("info.diagnostic.none"), INFO_ROW_H));
            rows.Add(new InfoRow(T("info.diagnostic.command"),
                T("info.diagnostic.commandValue", new { npc = npcName }), INFO_ROW_H));
        }

        private static string ValueOrDash(string value) =>
            string.IsNullOrWhiteSpace(value) ? "—" : value;

        private static string ShortFileName(string path) =>
            string.IsNullOrEmpty(path) ? "—" : Path.GetFileName(path);
#endif

        private string RouteStatusLabel()
        {
            var status = _registry.BuildStatus;
            if (!string.IsNullOrEmpty(status.LastError))
                return T("info.routeStatus.failed");
            if (status.IsRunning)
                return T("info.routeStatus.building", new
                {
                    done = status.Completed,
                    total = status.Total
                });
            return T("info.routeStatus.ready");
        }

        private string SyncStateLabel(RouteSyncState state) =>
            state switch
            {
                RouteSyncState.WaitingForHost => T("info.network.waiting"),
                RouteSyncState.Synced         => T(Context.IsMainPlayer
                    ? "info.network.hostSynced" : "info.network.synced"),
                RouteSyncState.Fallback       => T("info.network.fallback"),
                RouteSyncState.VersionMismatch => T("info.network.versionMismatch"),
                RouteSyncState.SnapshotTooLarge => T("info.network.snapshotTooLarge"),
                RouteSyncState.SendFailed     => T("info.network.sendFailed"),
                _                             => T("info.network.waiting")
            };

        private Rectangle InfoScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - 18, InfoContentTop + 4,
                INFO_SCROLL_W, Math.Max(10, InfoVisibleHeight - 8));

        private int InfoScrollThumbH(Rectangle track) =>
            UiMath.ThumbHeight(track.Height, _infoContentHeight, InfoVisibleHeight, 24);

        private void DrawInfoScrollbar(SpriteBatch b)
        {
            var track = InfoScrollTrackRect();
            int thumbH = InfoScrollThumbH(track);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                _infoScroll, MaxInfoScroll);

            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
        }

        private void ApplyInfoScrollFromY(int y)
        {
            if (MaxInfoScroll <= 0) return;

            var track = InfoScrollTrackRect();
            _infoScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                InfoScrollThumbH(track), MaxInfoScroll);
        }

        private void ScrollInfo(int delta)
        {
            _infoScroll = MathHelper.Clamp(_infoScroll + delta, 0, MaxInfoScroll);
        }

        private void ClickInfo(int x, int y)
        {
            if (MaxInfoScroll <= 0 || !InfoScrollTrackRect().Contains(x, y)) return;

            _infoScrollbarDragging = true;
            ApplyInfoScrollFromY(y);
            Game1.playSound("smallSelect");
        }

        /// <summary>Строит список пар (источник, количество NPC) для вкладки «Инфо». Вызывается только при изменении NpcModSource, а не каждый кадр.</summary>
        private List<(string Source, int Count)> BuildSourceGroups()
        {
            var dict = new Dictionary<string, int>();
            foreach (var kvp in _registry.NpcModSource)
            {
                if (dict.TryGetValue(kvp.Value, out int cnt))
                    dict[kvp.Value] = cnt + 1;
                else
                    dict[kvp.Value] = 1;
            }

            var list = new List<(string Source, int Count)>(dict.Count);
            foreach (var kvp in dict)
                list.Add((kvp.Key, kvp.Value));

            // Сортируем по имени источника без LINQ-аллокаций.
            list.Sort((a, b) => string.Compare(a.Source, b.Source, StringComparison.Ordinal));
            return list;
        }
    }
}