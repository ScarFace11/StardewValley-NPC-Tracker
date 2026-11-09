using System;

namespace NpcTrackerMod.Core
{
    /// <summary>Страницы тултипа тайла: по три NPC, последняя страница может быть неполной.</summary>
    public static class TooltipPaging
    {
        /// <summary>Число страниц; ноль, если NPC нет или размер страницы задан неверно.</summary>
        public static int PageCount(int total, int pageSize) =>
            total <= 0 || pageSize <= 0 ? 0 : (total + pageSize - 1) / pageSize;

        /// <summary>Держит номер страницы в допустимых пределах.</summary>
        public static int ClampPage(int page, int total, int pageSize)
        {
            int pages = PageCount(total, pageSize);
            return pages == 0 ? 0 : Math.Clamp(page, 0, pages - 1);
        }

        /// <summary>Индекс первого NPC на странице.</summary>
        public static int Start(int page, int pageSize) =>
            Math.Max(0, page) * Math.Max(0, pageSize);

        /// <summary>Индекс после последнего NPC на странице, ограниченный общим числом.</summary>
        public static int End(int page, int total, int pageSize) =>
            Math.Min(Math.Max(0, total), Start(page, pageSize) + Math.Max(0, pageSize));
    }
}
