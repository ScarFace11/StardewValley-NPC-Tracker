namespace NpcTrackerMod.Core
{
    /// <summary>Что показывает список «Главного»: эту локацию, всех жителей или только выделенных.</summary>
    public enum MainScope
    {
        Here,
        All,
        Selected
    }

    /// <summary>Что показывает список: ближайшее событие, место в выбранное время или события локации.</summary>
    public enum MainViewMode
    {
        Schedule,
        AtTime,
        Location
    }

    /// <summary>Группа строк «По локации»: все события, кто здесь, приходы или уходы.</summary>
    public enum MainLocationFilter
    {
        All,
        Here,
        Arrive,
        Leave
    }

    /// <summary>Что происходит с жителем: стоит, меняет точку, идёт по записи расписания, уходит, закончил день или потерял локацию.</summary>
    public enum MainRowKind
    {
        Here,
        Moves,
        Scheduled,
        Leaves,
        Finished,
        UnknownLocation,
        Arrive,
        NoSchedule
    }

    /// <summary>Строка главного экрана: NPC и ближайшая запись расписания или смена точки.</summary>
    public readonly struct MainPresenceRow
    {
        public MainPresenceRow(string npcName, int? minutesLeft, int leaveTime,
            string destination, MainRowKind kind, string location = null,
            string scheduleElsewhere = null)
        {
            NpcName = npcName;
            MinutesLeft = minutesLeft;
            LeaveTime = leaveTime;
            Destination = destination;
            Kind = kind;
            Location = location;
            ScheduleElsewhere = scheduleElsewhere;
        }

        public string NpcName { get; }
        public int? MinutesLeft { get; }
        public int LeaveTime { get; }
        public string Destination { get; }
        public MainRowKind Kind { get; }

        /// <summary>Где житель находится сейчас: нужно строкам и карточке вне режима «этой локации».</summary>
        public string Location { get; }

        /// <summary>Куда расписание ставит жителя на эту минуту, если это не его фактическая локация.</summary>
        public string ScheduleElsewhere { get; }

        /// <summary>True — NPC покидает локацию, false — меняет точку внутри неё.</summary>
        public bool LeavesLocation => Kind == MainRowKind.Leaves;

        /// <summary>Все записи расписания на сегодня уже прошли.</summary>
        public bool ScheduleFinished => Kind == MainRowKind.Finished;

        /// <summary>Локация NPC сейчас неизвестна: строка остаётся видимой без времени.</summary>
        public bool LocationUnknown => Kind == MainRowKind.UnknownLocation;

        /// <summary>У жителя нет данных расписания: показывать «здесь» было бы неправдой.</summary>
        public bool ScheduleMissing => Kind == MainRowKind.NoSchedule;
    }
}
