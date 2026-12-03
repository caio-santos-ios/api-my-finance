using System.Collections;
using System.Reflection;

namespace api_finances.src.Shared.Utils
{
    public static class SortUtil
    {
        /// <summary>
        /// Sorts an in-memory sequence by property name (case-insensitive) for non-paginated endpoints.
        /// </summary>
        public static List<T> SortList<T>(IEnumerable<T> source, string? orderBy, string? sort)
        {
            List<T> list = source.ToList();
            if (string.IsNullOrWhiteSpace(orderBy) || list.Count <= 1)
                return list;

            bool desc = string.Equals(sort, "desc", StringComparison.OrdinalIgnoreCase);
            string key = orderBy.Trim();

            IOrderedEnumerable<T> ordered = desc
                ? list.OrderByDescending(item => GetSortValue(item, key), SortObjectComparer.Instance)
                : list.OrderBy(item => GetSortValue(item, key), SortObjectComparer.Instance);

            return ordered.ToList();
        }

        private static object? GetSortValue(object? item, string propertyName)
        {
            if (item == null) return null;

            if (item is IDictionary<string, object?> dict)
            {
                foreach (var kv in dict)
                {
                    if (string.Equals(kv.Key, propertyName, StringComparison.OrdinalIgnoreCase))
                        return kv.Value;
                }
                return null;
            }

            PropertyInfo? prop = item.GetType().GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

            return prop?.GetValue(item);
        }

        private sealed class SortObjectComparer : IComparer<object?>
        {
            public static readonly SortObjectComparer Instance = new();

            public int Compare(object? x, object? y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x == null) return -1;
                if (y == null) return 1;

                if (x is string sx && y is string sy)
                    return string.Compare(sx, sy, StringComparison.OrdinalIgnoreCase);

                if (x is IComparable cx && x.GetType() == y.GetType())
                    return cx.CompareTo(y);

                if (decimal.TryParse(x.ToString(), out decimal dx) && decimal.TryParse(y.ToString(), out decimal dy))
                    return dx.CompareTo(dy);

                return string.Compare(x.ToString(), y.ToString(), StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
