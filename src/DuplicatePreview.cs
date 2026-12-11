using System;
using System.Collections.Generic;

namespace EasyWireNumber
{
    // Input is the loaded snapshot order, not the current display order.
    internal static class DuplicatePreview
    {
        internal static IEnumerable<Tuple<T,T>> Build<T>(IEnumerable<T> loaded, Func<T,string> fullPage, Func<T,string> designation)
        {
            var first = new Dictionary<Tuple<string,string>,T>();
            foreach (var item in loaded)
            {
                string page = fullPage(item), number = designation(item);
                if (string.IsNullOrWhiteSpace(page) || string.IsNullOrWhiteSpace(number)) continue;
                var key = Tuple.Create(page, number);
                T keeper;
                if (first.TryGetValue(key, out keeper)) yield return Tuple.Create(keeper, item);
                else first.Add(key, item);
            }
        }
    }
}
