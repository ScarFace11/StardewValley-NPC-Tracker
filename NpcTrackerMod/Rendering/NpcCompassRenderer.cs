using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using NpcTrackerMod.UI;
using StardewValley;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Голова и стрелка у края экрана: куда идти к NPC или ко входу в его локацию.</summary>
    internal sealed class NpcCompassRenderer
    {
        private const int MarkerSize = 40;
        private const int MarkerHalf = MarkerSize / 2;
        // Отступ от края вьюпорта: голова не липнет к краю, украшения остаются внутри.
        private const int EdgePad = 16;
        private const int MarkerStep = 44;
        private const float ArrowScale = 2.4f;
        private const float InScreenGap = 36f;
        // Близкую цель не перекрываем маркером: трети меньшей стороны экрана достаточно.
        private const float HideDistanceFactor = 1f / 3f;
        // Далекий маршрут пересчитывается редко: NPC в другой локации не требует точности каждого кадра.
        private const int FarRefreshTicks = 300;

        private enum Edge { Top, Bottom, Left, Right }

        private struct Marker
        {
            public NPC Npc;
            public Vector2 Target;
            public Vector2 Position;
            public Edge Edge;
            public float Along;
            public float IdealAlong;
            public bool OnScreen;
            public int Distance;
            public int Count;
        }

        private readonly NpcRegistry _registry;
        private readonly ModState _state;
        private readonly ModConfig _config;
        private readonly Dictionary<string, EntranceCache> _entrances =
            new Dictionary<string, EntranceCache>(StringComparer.OrdinalIgnoreCase);
        private string _entrancesLocation;

        // Буферы кадра: списки, таблицы и строки живут между кадрами, чтобы Draw не аллоцировал.
        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Marker> _mergedMarkers = new List<Marker>();
        private readonly Dictionary<long, int> _mergeIndex = new Dictionary<long, int>();
        private readonly List<int> _edgeIndices = new List<int>();
        private readonly List<string> _trackedNames = new List<string>();
        private readonly HashSet<string> _trackedSeen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<int, string> _distanceText = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _extraCountText = new Dictionary<int, string>();

        // Делегаты для выбора входа: без них каждая пересборка создаёт замыкание.
        private static readonly Func<string, string, IReadOnlyList<string>> PathFinder =
            LocationTravel.FindPath;
        private static readonly Func<string, IReadOnlyList<CompassCandidate>> PortalOf =
            LocationTravel.GetPortals;

        private struct EntranceCache
        {
            public int Tick;
            public int TileX;
            public int TileY;
            // Только часть «вход → NPC»: дорога от игрока до входа меняется каждый кадр.
            public int RestDistance;
            // Локация NPC на момент расчёта: переезд делает кеш негодным.
            public string Location;
        }

        public NpcCompassRenderer(NpcRegistry registry, ModState state, ModConfig config)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void Draw(SpriteBatch batch)
        {
            if (batch == null || !_config.ShowNpcCompass) return;

            var location = Game1.currentLocation;
            if (location == null) return;

            // Смена локации меняет и кандидатов, и сам маршрут: кеш прошлой локации больше не годится.
            if (!SameLocation(location.Name, _entrancesLocation))
            {
                _entrances.Clear();
                _entrancesLocation = location.Name;
            }

            var viewport = Game1.uiViewport;
            var inner = new Rectangle(EdgePad + MarkerHalf, EdgePad + MarkerHalf,
                viewport.Width - (EdgePad + MarkerHalf) * 2,
                viewport.Height - (EdgePad + MarkerHalf) * 2);
            if (inner.Width <= MarkerHalf * 2 || inner.Height <= MarkerHalf * 2) return;

            var center = new Vector2(viewport.Width / 2f, viewport.Height / 2f);
            var hideDistance = Math.Min(viewport.Width, viewport.Height) * HideDistanceFactor;
            var playerTile = Game1.player?.TilePoint ?? new Point(0, 0);
            // Камера упирается в край локации, и игрок стоит не в центре: близость меряется от самого игрока.
            var playerScreen = center;
            if (Game1.player != null)
            {
                var playerBox = Game1.player.GetBoundingBox();
                playerScreen = Game1.GlobalToLocal(Game1.viewport,
                    new Vector2(playerBox.Center.X, playerBox.Center.Y));
            }
            _markers.Clear();
            CollectTrackedNames(location);
            for (int i = 0; i < _trackedNames.Count; i++)
            {
                var npc = _registry.FindNpc(_trackedNames[i]);
                if (npc?.currentLocation == null) continue;

                Vector2 target;
                int distance;
                // Цель-варп не прячется: игрок идёт к нему, пока NPC в другой локации.
                bool warpTarget = false;
                if (SameLocation(npc.currentLocation.Name, location.Name))
                {
                    target = Game1.GlobalToLocal(Game1.viewport,
                        new Vector2(npc.GetBoundingBox().Center.X, npc.GetBoundingBox().Center.Y));
                    distance = TileDistance(npc.TilePoint, playerTile);
                }
                else
                {
                    // Маркер ведёт ко входу, а число показывает путь до самого NPC.
                    string key = npc.Name;
                    if (!_entrances.TryGetValue(key, out var cached)
                        || Game1.ticks - cached.Tick >= FarRefreshTicks
                        || !SameLocation(cached.Location, npc.currentLocation.Name))
                    {
                        if (!TryGetEntrance(location, npc.currentLocation.Name, npc.TilePoint,
                                playerTile, out var pick))
                        {
                            _entrances.Remove(key);
                            continue;
                        }

                        cached = new EntranceCache
                        {
                            Tick = Game1.ticks,
                            TileX = pick.TileX,
                            TileY = pick.TileY,
                            RestDistance = pick.RestDistance,
                            Location = npc.currentLocation.Name,
                        };
                        _entrances[key] = cached;
                    }

                    // Игрок→вход считается каждый кадр, вход→NPC берётся из кеша: число отстаёт только от NPC.
                    distance = TileDistance(new Point(cached.TileX, cached.TileY), playerTile)
                        + cached.RestDistance;
                    // Вход хранится в клетках, а маркеры живут в экранных пикселях.
                    target = Game1.GlobalToLocal(Game1.viewport, EntrancePixel(cached.TileX, cached.TileY));
                    warpTarget = true;
                }

                bool onScreen = inner.Contains((int)target.X, (int)target.Y);
                // Близкую цель не перекрываем маркером: игрок уже видит NPC.
                if (!warpTarget && onScreen
                    && Vector2.Distance(target, playerScreen) < hideDistance) continue;

                Vector2 delta = target - center;
                if (delta.LengthSquared() < 1f) delta = new Vector2(0f, -1f);

                var marker = new Marker
                {
                    Npc = npc,
                    Target = target,
                    OnScreen = onScreen,
                    Distance = distance,
                };

                if (onScreen)
                {
                    // На экране маркер идёт к самой точке и остаётся между ней и игроком.
                    Vector2 away = target - playerScreen;
                    away = away.LengthSquared() < 1f ? new Vector2(0f, -1f) : Vector2.Normalize(away);
                    Vector2 position = target - away * (MarkerHalf + InScreenGap);
                    marker.Position = new Vector2(
                        MathHelper.Clamp(position.X, inner.Left, inner.Right),
                        MathHelper.Clamp(position.Y, inner.Top, inner.Bottom));
                }
                else
                {
                    float halfW = inner.Width / 2f;
                    float halfH = inner.Height / 2f;
                    float tx = Math.Abs(delta.X) < 0.01f ? float.MaxValue : halfW / Math.Abs(delta.X);
                    float ty = Math.Abs(delta.Y) < 0.01f ? float.MaxValue : halfH / Math.Abs(delta.Y);
                    float t = Math.Min(tx, ty);
                    Vector2 edge = center + delta * t;

                    marker.Edge = tx < ty
                        ? (delta.X > 0f ? Edge.Right : Edge.Left)
                        : (delta.Y > 0f ? Edge.Bottom : Edge.Top);
                    marker.IdealAlong = marker.Edge == Edge.Left || marker.Edge == Edge.Right
                        ? edge.Y
                        : edge.X;
                }

                _markers.Add(marker);
            }

            MergeAtSamePoint();
            PlaceMarkers(_mergedMarkers, inner);
            for (int i = 0; i < _mergedMarkers.Count; i++)
                DrawMarker(batch, _mergedMarkers[i]);
        }

        // Несколько NPC на одной точке дают одну голову со счётчиком остальных.
        private void MergeAtSamePoint()
        {
            _mergedMarkers.Clear();
            _mergeIndex.Clear();
            for (int i = 0; i < _markers.Count; i++)
            {
                var marker = _markers[i];
                long key = ((long)(int)Math.Round(marker.Target.X) << 32)
                    ^ (uint)(int)Math.Round(marker.Target.Y);
                if (_mergeIndex.TryGetValue(key, out int at))
                {
                    var kept = _mergedMarkers[at];
                    kept.Count++;
                    // В счётчике остаётся ближайший путь: соседняя голова не должна его увеличивать.
                    if (marker.Distance < kept.Distance) kept.Distance = marker.Distance;
                    _mergedMarkers[at] = kept;
                    continue;
                }

                marker.Count = 1;
                _mergeIndex[key] = _mergedMarkers.Count;
                _mergedMarkers.Add(marker);
            }
        }

        // Без выбора компас показывает только жителей текущей локации: иначе в модпаке горят десятки лиц.
        private void CollectTrackedNames(GameLocation location)
        {
            _trackedNames.Clear();
            _trackedSeen.Clear();

            if (_config.NpcCompassSelectedOnly)
            {
                foreach (string name in _state.SelectedNpcNames)
                {
                    string canonical = _registry.CanonicalName(name);
                    if (!string.IsNullOrEmpty(canonical) && _trackedSeen.Add(canonical))
                        _trackedNames.Add(canonical);
                }

                return;
            }

            var villagers = _registry.Villagers;
            for (int i = 0; i < villagers.Count; i++)
            {
                string name = villagers[i].Name;
                if (!_trackedSeen.Add(name)) continue;

                var npc = _registry.FindNpc(name);
                if (npc?.currentLocation == null) continue;
                if (!SameLocation(npc.currentLocation.Name, location.Name)) continue;

                _trackedNames.Add(name);
            }
        }

        // Маркеры одного края раскладываются без наложений; при переполнении шаг сжимается.
        private void PlaceMarkers(List<Marker> markers, Rectangle inner)
        {
            for (int edgeIndex = 0; edgeIndex < 4; edgeIndex++)
            {
                var edge = (Edge)edgeIndex;
                var indices = _edgeIndices;
                indices.Clear();
                for (int i = 0; i < markers.Count; i++)
                    if (!markers[i].OnScreen && markers[i].Edge == edge) indices.Add(i);
                if (indices.Count == 0) continue;

                // Вставками: сортировка делегатом ловила бы маркеры в замыкание на каждом кадре.
                for (int i = 1; i < indices.Count; i++)
                {
                    int value = indices[i];
                    float along = markers[value].IdealAlong;
                    int at = i - 1;
                    while (at >= 0 && markers[indices[at]].IdealAlong > along)
                    {
                        indices[at + 1] = indices[at];
                        at--;
                    }
                    indices[at + 1] = value;
                }
                float min = edge == Edge.Left || edge == Edge.Right ? inner.Top : inner.Left;
                float max = edge == Edge.Left || edge == Edge.Right ? inner.Bottom : inner.Right;
                float step = indices.Count > 1
                    ? Math.Min(MarkerStep, (max - min) / (indices.Count - 1))
                    : MarkerStep;

                float cursor = min;
                for (int i = 0; i < indices.Count; i++)
                {
                    var marker = markers[indices[i]];
                    marker.Along = Math.Max(MathHelper.Clamp(marker.IdealAlong, min, max), cursor);
                    markers[indices[i]] = marker;
                    cursor = marker.Along + step;
                }

                cursor = max;
                for (int i = indices.Count - 1; i >= 0; i--)
                {
                    var marker = markers[indices[i]];
                    marker.Along = Math.Min(marker.Along, cursor);
                    marker.Along = Math.Max(marker.Along, min);
                    markers[indices[i]] = marker;
                    cursor = marker.Along - step;
                }

                for (int i = 0; i < indices.Count; i++)
                {
                    var marker = markers[indices[i]];
                    marker.Position = edge switch
                    {
                        Edge.Left => new Vector2(inner.Left, marker.Along),
                        Edge.Right => new Vector2(inner.Right, marker.Along),
                        Edge.Top => new Vector2(marker.Along, inner.Top),
                        _ => new Vector2(marker.Along, inner.Bottom),
                    };
                    markers[indices[i]] = marker;
                }
            }
        }

        private void DrawMarker(SpriteBatch batch, Marker marker)
        {
            var box = new Rectangle((int)marker.Position.X - MarkerHalf,
                (int)marker.Position.Y - MarkerHalf, MarkerSize, MarkerSize);
            Vector2 toTarget = marker.Target - marker.Position;
            Vector2 direction = toTarget.LengthSquared() < 0.01f
                ? new Vector2(0f, -1f)
                : Vector2.Normalize(toTarget);
            // Стрелка стоит со стороны игрока и смотрит на NPC; у края экрана та же сторона уводит её внутрь.
            var arrowPosition = marker.Position - direction * (MarkerHalf + 16f);
            DeltaDirection(marker.Position, marker.Target, out float angle);

            batch.Draw(Game1.mouseCursors, arrowPosition, new Rectangle(365, 495, 12, 11),
                Color.White, angle, new Vector2(6f, 5.5f), ArrowScale, SpriteEffects.None, 0.9f);

            // Число стоит с внешней стороны маркера, чтобы не закрывать цель.
            Vector2 badgeCenter = marker.Position - direction * (MarkerHalf + 50f);
            DrawDistance(batch, badgeCenter, marker.Distance);

            var face = box;
            if (!NpcAvatarDraw.TryDraw(batch, marker.Npc, marker.Npc.Portrait, face,
                    preferPortrait: !_config.ShowGameFaces))
            {
                string initial = string.IsNullOrEmpty(marker.Npc.Name)
                    ? "?"
                    : marker.Npc.Name.Substring(0, 1);
                UiText.Draw(batch, Game1.smallFont, initial, face, UiColors.Ink,
                    UiTextAlign.Center, 1f, true, 0.9f, null);
            }

            DrawExtraCount(batch, box, marker.Count);
        }

        // Счётчик остальных NPC у той же точки: светлым по тёмной тени, без рамок.
        private void DrawExtraCount(SpriteBatch batch, Rectangle box, int count)
        {
            if (count <= 1) return;

            string text = ExtraText(count - 1);
            const float scale = 0.8f;
            var size = Game1.smallFont.MeasureString(text) * scale;
            // Счётчик стоит под портретом, а не поверх лица.
            var position = new Vector2(box.Right - size.X, box.Bottom + 1f);
            batch.DrawString(Game1.smallFont, text, position + new Vector2(1f, 1f),
                Color.Black * 0.55f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.92f);
            batch.DrawString(Game1.smallFont, text, position, Color.White,
                0f, Vector2.Zero, scale, SpriteEffects.None, 0.93f);
        }

        private void DrawDistance(SpriteBatch batch, Vector2 center, int tiles)
        {
            string text = CachedText(_distanceText, tiles);
            // Ширина по трём цифрам: число меняется при ходьбе, а плашка не дёргается.
            var size = Game1.smallFont.MeasureString("999");
            int width = Math.Max(24, (int)Math.Ceiling(size.X) + 10);
            int height = Math.Max(20, (int)Math.Ceiling(Game1.smallFont.MeasureString("A").Y) + 2);
            var rect = new Rectangle((int)center.X - width / 2, (int)center.Y - height / 2,
                width, height);

            UiTheme.DrawWoodTrack(batch, rect, Color.White);
            UiText.Draw(batch, Game1.smallFont, text, rect, UiColors.Ink,
                UiTextAlign.Center, 1f, true, 0.91f, null);
        }

        // Счётчик остальных тоже кешируется: "+n" — та же строка от кадра к кадру.
        private string ExtraText(int extra)
        {
            if (_extraCountText.TryGetValue(extra, out string text)) return text;

            text = "+" + extra.ToString();
            _extraCountText[extra] = text;
            return text;
        }

        // Строка числа кешируется: ToString в кадре на каждый маркер — лишний мусор для GC.
        private static string CachedText(Dictionary<int, string> cache, int value)
        {
            if (cache.TryGetValue(value, out string text)) return text;

            text = value.ToString();
            cache[value] = text;
            return text;
        }

        private static void DeltaDirection(Vector2 from, Vector2 to, out float angle)
        {
            Vector2 delta = to - from;
            angle = delta.LengthSquared() < 0.01f ? -MathHelper.PiOver2 : (float)Math.Atan2(delta.Y, delta.X);
        }

        // Самый короткий вход из текущей локации по оценке дороги до самого NPC.
        private static bool TryGetEntrance(GameLocation location, string target, Point npcTile,
            Point playerTile, out CompassPick pick)
        {
            pick = default;

            // Входы (варпы и двери) уже собраны для графа переходов: дверь точки прибытия не сообщает.
            return CompassRoute.Choose(location.Name, target, playerTile.X, playerTile.Y,
                npcTile.X, npcTile.Y, LocationTravel.GetPortals(location.Name),
                PathFinder, out pick, PortalOf);
        }

        private static Vector2 EntrancePixel(int tileX, int tileY)
        {
            int tileSize = Game1.tileSize;
            return new Vector2(tileX * tileSize + tileSize / 2f, tileY * tileSize + tileSize / 2f);
        }

        private static int TileDistance(Point left, Point right)
        {
            int dx = left.X - right.X;
            int dy = left.Y - right.Y;
            return (int)Math.Round(Math.Sqrt(dx * dx + dy * dy));
        }

        private static bool SameLocation(string left, string right) =>
            string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
