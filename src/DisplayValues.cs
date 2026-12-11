using System;
using System.Globalization;

namespace EasyWireNumber
{
    internal static class DisplayValues
    {
        internal static bool EmptyPin(bool pinExists,string name){return pinExists && string.IsNullOrWhiteSpace(name);}
        internal static string EndpointText(string device,string pin){return string.IsNullOrWhiteSpace(device)?(pin??string.Empty):string.IsNullOrWhiteSpace(pin)?device:device+":"+pin;}
        internal static int CompareGrid(string a,string b,bool numeric)
        {
            if(numeric){decimal x,y;bool ax=decimal.TryParse(a,NumberStyles.Float,CultureInfo.InvariantCulture,out x),by=decimal.TryParse(b,NumberStyles.Float,CultureInfo.InvariantCulture,out y);if(ax!=by)return ax?-1:1;if(ax&&x!=y)return x.CompareTo(y);}
            return StringComparer.CurrentCulture.Compare(a,b);
        }
        internal static string Caption(string chinese,string neutral,string raw)
        {
            string value=!string.IsNullOrWhiteSpace(chinese)?chinese:!string.IsNullOrWhiteSpace(neutral)?neutral:raw;
            const string marker="??_??@";
            return value.StartsWith(marker,StringComparison.Ordinal)?value.Substring(marker.Length):value;
        }
        internal static string MappingLine(string awg,string area,int row)
        {
            awg=awg.Trim(); area=area.Trim(); decimal n;
            if(!decimal.TryParse(area,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n<=0||awg.Length==0||awg.IndexOfAny(new[]{'=','\r','\n'})>=0)
                throw new FormatException("第 "+row+" 行：请填写 AWG 规格和大于零的截面积（小数用点号）。");
            return area+"="+awg;
        }
    }
}
