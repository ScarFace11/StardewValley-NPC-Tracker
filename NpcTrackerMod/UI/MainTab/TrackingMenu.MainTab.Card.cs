using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
        private (Rectangle Avatar, int TextX, int TextW, int LineY) MainCardLayout(Rectangle card)
        {
            var avatar = new Rectangle(card.X + 10, card.Y + (card.Height - MainCardAvatar) / 2,
                MainCardAvatar, MainCardAvatar);
            int textX = avatar.Right + 10;
            return (avatar, textX, Math.Max(1, card.Right - 10 - textX),
                card.Y + Math.Max(MAIN_CARD_PAD_Y, (card.Height - MainLineH * 2) / 2));
        }

        private void DrawMainNext(SpriteBatch b, MainFrame frame, Point mouse)
        {
            if (!(MainCardRect(frame) is Rectangle card)) return;

            UiTheme.DrawRowBox(b, card, Color.White);
            DrawMainCard(b, frame, card, mouse);

            // Подсказка про ПКМ: карточка ведёт в инспектор тайла так же, как строка списка.
            string npc = frame.EmptySelected ? null : frame.Nearest.NpcName;
            bool onFav = MainCardFavRect(frame) is Rectangle fav && fav.Contains(mouse);
            if (!string.IsNullOrEmpty(npc) && !onFav && card.Contains(mouse) && _hoverText == null)
                _hoverText = T("main.inspect.tip");
        }

        // Сердечко на карточке и добавляет жителя в избранное, и снимает его оттуда.
        private Rectangle? MainCardFavRect(MainFrame frame)
        {
            if (!(MainCardRect(frame) is Rectangle card)
                || frame.EmptySelected
                || string.IsNullOrEmpty(frame.Nearest.NpcName)) return null;

            int lineY = MainCardLayout(card).LineY;
            return new Rectangle(card.Right - 10 - MAIN_FAV_W,
                lineY + (MainLineH - MAIN_FAV_H) / 2, MAIN_FAV_W, MAIN_FAV_H);
        }

        // Прямоугольник карточки; null — когда карточки нет или она не влезла.
        private Rectangle? MainCardRect(MainFrame frame)
        {
            if (frame.CardH <= 0) return null;

            var card = new Rectangle(MainLeft, MainCardTop, MainWidth, frame.CardH);
            // На очень крупном UI карточка не заезжает на нижнюю строку времени.
            return !MainRowVisible(card) || card.Bottom > frame.ListBottom ? (Rectangle?)null : card;
        }

        // Карточка над таблицей: режим задаёт только тексты, раскладка и подсказки общие.
        private void DrawMainCard(SpriteBatch b, MainFrame frame, Rectangle card, Point mouse)
        {
            bool locationMode = frame.ViewMode == MainViewMode.Location;
            if (frame.EmptySelected)
            {
                DrawMainNextEmpty(b, card, "main.next.emptyTitle", "main.next.emptyDetail");
                return;
            }

            var row = frame.Nearest;
            if (string.IsNullOrEmpty(row.NpcName))
            {
                bool anyLocationRow = frame.LocationCounts.Here + frame.LocationCounts.Arrive
                    + frame.LocationCounts.Leave > 0;
                DrawMainNextEmpty(b, card,
                    locationMode
                        ? anyLocationRow ? "main.location.emptyGroup" : "main.location.emptyNow"
                        : "main.next.noNpcTitle",
                    locationMode ? null : "main.next.noNpcDetail");
                return;
            }

            var (avatar, textX, textW, lineY) = MainCardLayout(card);
            string displayName = _registry.DisplayNameOf(row.NpcName);
            DrawMainAvatar(b, avatar, row.NpcName);
            // Заголовок не заезжает под сердечко, подробности по-прежнему во всю ширину.
            int titleW = textW;
            if (MainCardFavRect(frame) is Rectangle fav)
            {
                titleW = Math.Max(1, textW - MAIN_FAV_W - MAIN_FAV_GAP);
                DrawMainFavIcon(b, fav, row.NpcName, mouse, true);
            }

            // В «На время» заголовок — имя, а абсолютное время стоит в подробности: «до 18:20 · …».
            bool atTime = frame.ViewMode == MainViewMode.AtTime;
            int? cardMinutes = atTime ? null : row.MinutesLeft;

            // Заголовок общий для режимов: время пишется, только когда его есть от чего считать.
            string title = cardMinutes is int minutes
                && !(locationMode ? row.Kind == MainRowKind.Here : row.ScheduleFinished)
                ? T("main.next.title", new
                {
                    npc = displayName,
                    time = T("main.now.until", new { time = MainMinutesLabel(minutes) }),
                })
                : displayName;

            string detail = null;
            string travel = null;

            if (locationMode)
            {
                bool here = row.Kind == MainRowKind.Here;
                bool arrive = row.Kind == MainRowKind.Arrive;
                if (here)
                {
                    string location = DisplayLocationName(MainLocationNow);
                    string next = MainNextPlace(row);
                    detail = row.LeaveTime > 0
                        ? next != null
                            ? T("main.location.cardHereUntilNext", new
                            {
                                location,
                                time = DisplayText.Time(row.LeaveTime),
                                next = DisplayLocationName(next),
                            })
                            : T("main.location.cardHereUntil", new
                            {
                                location,
                                time = DisplayText.Time(row.LeaveTime),
                            })
                        : row.ScheduleElsewhere != null
                            ? T("main.location.cardHereElsewhere", new
                            {
                                location,
                                schedule = DisplayLocationName(row.ScheduleElsewhere),
                            })
                            : T("main.location.cardHereNoTime", new { location });
                }
                else if (arrive && string.IsNullOrEmpty(row.Location))
                {
                    detail = T("main.location.cardAt",
                        new { time = DisplayText.Time(row.LeaveTime) });
                }
                else if (arrive)
                {
                    detail = T("main.location.cardFrom", new
                    {
                        location = DisplayLocationName(row.Location),
                        time = DisplayText.Time(row.LeaveTime),
                    });
                }
                else
                {
                    detail = T("main.location.cardTo", new
                    {
                        location = DisplayLocationName(row.Destination),
                        time = DisplayText.Time(row.LeaveTime),
                    });
                }

                if (!here)
                {
                    string kicker = T(arrive ? "main.location.arrives" : "main.location.leaves");
                    // Одна фраза без знака: «придёт из Магазина Пьера в 18:00».
                    detail = kicker + " " + detail;
                }

                // Справа — сколько идти до этой локации: видно, успеваешь ли к событию.
                travel = MainTravelLabel();
            }
            else if (atTime)
            {
                // Карточка описывает жителя так же, как его строка: сейчас, конец стоянки и следующая локация.
                detail = MainAtTimeDetail(row, withCurrentLocation: true);
            }
            else
            {
                string body = null;
                if (row.MinutesLeft is int)
                {
                    if (row.LeavesLocation && !string.IsNullOrEmpty(row.Destination))
                    {
                        body = frame.Scope == MainScope.Here
                            ? T("main.next.detail", new
                            {
                                location = DisplayLocationName(row.Destination),
                                time = DisplayText.Time(row.LeaveTime),
                            })
                            : T("main.next.detailFrom", new
                            {
                                from = DisplayLocationName(row.Location),
                                destination = DisplayLocationName(row.Destination),
                                time = DisplayText.Time(row.LeaveTime),
                            });
                    }
                    else
                    {
                        body = row.Kind == MainRowKind.Scheduled
                            ? T("main.next.scheduleDetail",
                                new { location = DisplayLocationName(row.Location) })
                            : T("main.next.moveDetail",
                                new { location = DisplayLocationName(row.Location) });
                    }
                }
                else if (row.ScheduleFinished)
                {
                    body = T("inspect.scheduleFinished");
                }

                // Вместо ярлыка «УХОД» — фраза: что и когда случится.
                detail = body;
            }

            UiText.Draw(b, Game1.smallFont, title,
                new Rectangle(textX, lineY, titleW, MainLineH),
                UiColors.Wood, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            int travelW = travel == null
                ? 0
                : Math.Min(MainLabelW(travel) + 2, Math.Max(1, textW / 2));
            if (detail != null)
                UiText.Draw(b, Game1.smallFont, detail,
                    new Rectangle(textX, lineY + MainLineH,
                        Math.Max(1, textW - (travelW > 0 ? travelW + 6 : 0)), MainLineH),
                    UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);

            if (travel == null) return;

            var travelRect = new Rectangle(card.Right - 10 - travelW, lineY + MainLineH,
                travelW, MainLineH);
            UiText.Draw(b, Game1.smallFont, travel, travelRect,
                UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f, null);
            if (travelRect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _hoverText = T("main.location.travel.tip");
        }

        // Пустая карточка держит высоту и место, чтобы шапка и список не подпрыгивали.
        private void DrawMainNextEmpty(SpriteBatch b, Rectangle card, string titleKey, string detailKey)
        {
            int textX = card.X + 16;
            int textW = Math.Max(1, card.Right - 16 - textX);
            // Одна строка — когда у пустого состояния нет пояснения под заголовком.
            if (detailKey == null)
            {
                UiText.Draw(b, Game1.smallFont, T(titleKey),
                    new Rectangle(textX, card.Y + (card.Height - MainLineH) / 2,
                        textW, MainLineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
                return;
            }

            int lineY = card.Y + Math.Max(MAIN_CARD_PAD_Y, (card.Height - MainLineH * 2) / 2);

            UiText.Draw(b, Game1.smallFont, T(titleKey),
                new Rectangle(textX, lineY, textW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);
            UiText.Draw(b, Game1.smallFont, T(detailKey),
                new Rectangle(textX, lineY + MainLineH, textW, MainLineH),
                UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
        }

        private Rectangle MainEmptySelectRect(MainFrame frame)
        {
            int height = Math.Min(UiMetrics.ButtonRowH, MainListHFor(frame));
            return new Rectangle(frame.ListLeft, frame.ListTop, frame.ListWidth,
                Math.Max(1, height));
        }

        // Поле поиска занимает свободную часть строки заголовка, не добавляя высоты.
    }
}
