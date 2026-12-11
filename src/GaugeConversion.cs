using System.Linq;

namespace EasyWireNumber
{
    internal static class GaugeConversion
    {
        internal static bool TryConvert(string[][] mapping, string unit, string value, out string nextUnit, out string nextValue)
        {
            nextUnit = unit;
            nextValue = value;
            if (unit != "AWG" && unit != "mm²") return false;
            int from = unit == "AWG" ? 1 : 0;
            var match = mapping.FirstOrDefault(pair => pair[from] == value);
            if (match == null) return false;
            nextUnit = from == 1 ? "mm²" : "AWG";
            nextValue = match[1 - from];
            return true;
        }
    }
}
