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
    /// <summary>Вкладка «Инфо»: только то, что нужно игроку: состояние мира, статус маршрутов и выбранные NPC.</summary>
    public partial class TrackingMenu
    {
        private int INFO_ROW_H       => UiMetrics.RowH;
        private int INFO_HEADER_H    => UiMetrics.SectionHeaderH;
        private const int INFO_LABEL_W     = 250;
        private int INFO_GAP_H       => UiMetrics.InfoGapH;

        // Прокрутка и рамка общие с Settings: та же ширина, инсет, шаг и минимальный бегунок.
        private readonly ScrollPane _infoPane = new ScrollPane();
        private List<InfoRow> _infoRows = new List<InfoRow>();

        private int InfoContentTop    => Frame.Top;
        private int InfoContentBottom => Frame.Bottom;
        private int InfoVisibleHeight => Frame.Height;
        private int MaxInfoScroll     => _infoPane.MaxOffset;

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

        /// <summary>Меряет текст Info в update: отрисовка и фокус читают готовые строки.</summary>
        private void UpdateInfoContent()
        {
            _infoRows = BuildInfoRows();

            int height = 0;
            foreach (var row in _infoRows)
                height += row.Height;

            _infoPane.Measure(height, InfoVisibleHeight);
        }

        private void DrawInfoTab(SpriteBatch b)
        {
            var frame = Frame;
            int x     = frame.Left;
            int right = frame.Right;
            int y     = frame.Top - _infoPane.Offset;

            foreach (var row in _infoRows)
            {
                // Строка рисуется только целиком внутри области контента.
                if (y >= frame.Top && y + row.Height <= frame.Bottom)
                    DrawInfoRow(b, row, x, y, right);

                y += row.Height;
            }

            _infoPane.Draw(b, frame);
        }

        private void DrawInfoRow(SpriteBatch b, InfoRow row, int x, int y, int right)
        {
            if (row.Header)
            {
                UiTheme.DrawSectionHeader(b, row.Label,
                    new Rectangle(x, y, right - x, INFO_HEADER_H),
                    full => _hoverText = full);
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

        private List<InfoRow> BuildInfoRows()
        {
            var rows = new List<InfoRow>
            {
                new InfoRow(T("info.currentState"), null, INFO_HEADER_H, header: true)
            };

            if (Context.IsWorldReady)
            {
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
            rows.Add(new InfoRow(T("info.meeting"), MeetingLabel(), INFO_ROW_H));

#if DEBUG
            // Диагностика модпака остаётся только в отладочной сборке.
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

            rows.Add(new InfoRow(null, null, INFO_GAP_H));

            // Короткая легенда: пунктир и рамку новичок иначе не свяжет с маршрутом.
            rows.Add(new InfoRow(T("info.legend"), null, INFO_HEADER_H, header: true));
            rows.Add(new InfoRow(null, T("info.legend.text"), INFO_ROW_H, text: true));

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
            rows.Add(new InfoRow(null, T("info.diagnostic.hint"), INFO_ROW_H, text: true));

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

        private Rectangle InfoScrollTrackRect() => _infoPane.Track(Frame);

        private void ScrollInfo(int delta) => _infoPane.ScrollBy(delta);

        /// <summary>Секции Info: смещение заголовка в контенте и его подпись.</summary>
        private List<(int Offset, string Label)> InfoSections()
        {
            var sections = new List<(int Offset, string Label)>();
            int offset = 0;
            foreach (var row in _infoRows)
            {
                if (row.Header) sections.Add((offset, row.Label));
                offset += row.Height;
            }

            return sections;
        }

        /// <summary>Полоса заголовка в экранных координатах: прокрутка сдвигает её вместе с текстом.</summary>
        private Rectangle InfoSectionRect(int offset) =>
            new Rectangle(Frame.Left, Frame.Top - _infoPane.Offset + offset,
                Frame.Width, INFO_HEADER_H);

        /// <summary>Ставит секцию к верху области, чтобы читать её с начала.</summary>
        private void ScrollInfoToSection(int offset)
        {
            if (!_infoPane.SetOffset(offset)) return;

            RebuildInteractive();
        }

        /// <summary>Подводит прокрутку Info к заголовку, на котором стоит фокус.</summary>
        private void EnsureInfoSnapVisible()
        {
            if (_activeTab != TabInfo || _interactive.Count == 0
                || _snapIndex >= _interactive.Count) return;

            var rect = _interactive[_snapIndex].Rect;
            var frame = Frame;
            int target = _infoPane.Offset;
            if (rect.Y < frame.Top) target += rect.Y - frame.Top;
            else if (rect.Bottom > frame.Bottom) target += rect.Bottom - frame.Bottom;

            if (!_infoPane.SetOffset(target)) return;

            RebuildInteractive();
        }

        private void ClickInfo(int x, int y)
        {
            if (!_infoPane.Scrollable || !InfoScrollTrackRect().Contains(x, y)) return;

            _infoPane.Dragging = true;
            _infoPane.ApplyFromY(y, Frame);
            Game1.playSound("smallSelect");
        }
    }
}