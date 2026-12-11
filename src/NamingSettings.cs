using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace EasyWireNumber
{
    public enum NamingMode { SourceTarget, SplitEndpoints, Plc, Identifier, Horizontal, Vertical }
    public enum RuleField
    {
        固定文本, 连接点, 项目计数, 页计数, 功能分配计数, 功能代号计数, 安装地点计数, 位置计数, 自定义结构计数,
        功能分配=1300, 功能分配带前缀=1340, 功能代号=1100, 功能代号带前缀=1140, 安装地点=1400, 安装地点带前缀=1440,
        位置=1200, 位置带前缀=1240, 自定义结构=1600, 自定义结构带前缀=1640, 设备=20008, 设备带前缀=20215, 完整设备=20006,
        页号=19022, 列号=19005, 行号=19006, 端子插针=20030, IO地址=20400, IO插头=20406, IO通道=20407, 电位=33000,
        截面积=31002, 截面积带单位=31007, 颜色编号=31004, 源端部=31051, 目标端部=31052, 目标连接名称=20077
    }
    public sealed class RulePart
    {
        public RuleField Field { get; set; }
        public string Text { get; set; }
        public int Width { get; set; }
        public int Fill { get; set; }
    }
    public sealed class NamingTemplate
    {
        public NamingMode Mode { get; set; }
        public List<RulePart> Parts { get; set; } = new List<RulePart>();
        internal string Render(Func<RuleField,string> resolve)
        {
            var result = new StringBuilder();
            foreach (var part in Parts)
            {
                var value = part.Field == RuleField.固定文本 ? part.Text ?? "" : resolve(part.Field);
                if (value == null) return null;
                result.Append(value.PadLeft(part.Width, (char)('0' + part.Fill)));
            }
            return result.ToString();
        }
    }
    public sealed class NamingSettings
    {
        public int Version { get; set; } = 1;
        public string BetweenEndpoints { get; set; } = "/";
        public int TargetProperty { get; set; } = 31009;
        public int TargetIndex { get; set; }
        internal const short FromLayer=-16002;
        internal const short DefaultNumberTextColor=1, DefaultSectionTextColor=0, DefaultWireColorTextColor=0;
        internal const double DefaultNumberTextHeight=1.8, DefaultSectionTextHeight=1.3, DefaultWireColorTextHeight=1.3;
        public short? NumberTextColor { get; set; } = DefaultNumberTextColor;
        public short? SectionTextColor { get; set; } = DefaultSectionTextColor;
        public short? WireColorTextColor { get; set; } = DefaultWireColorTextColor;
        public double NumberTextHeight { get; set; } = DefaultNumberTextHeight;
        public double SectionTextHeight { get; set; } = DefaultSectionTextHeight;
        public double WireColorTextHeight { get; set; } = DefaultWireColorTextHeight;
        internal short? TextInk(int id){return id==31011?NumberTextColor??FromLayer:id==31002||id==31007?SectionTextColor??FromLayer:id==31004?WireColorTextColor??FromLayer:(short?)null;}
        internal double? TextHeight(int id){return id==31011?NumberTextHeight:id==31002||id==31007?SectionTextHeight:id==31004?WireColorTextHeight:(double?)null;}
        public List<NamingTemplate> Rules { get; set; } = new List<NamingTemplate>();
        internal NamingTemplate Get(NamingMode mode) { return Rules.Single(r => r.Mode == mode); }
        internal static NamingSettings Defaults()
        {
            var settings = new NamingSettings();
            foreach (NamingMode mode in Enum.GetValues(typeof(NamingMode)))
            {
                var rule = new NamingTemplate { Mode = mode };
                var fields = mode == NamingMode.SourceTarget || mode == NamingMode.SplitEndpoints ? new[] { RuleField.设备, RuleField.固定文本, RuleField.连接点 }
                    : mode == NamingMode.Plc ? new[] { RuleField.IO地址 } : mode == NamingMode.Identifier ? new[] { RuleField.页号, RuleField.页计数 } : new[] { RuleField.项目计数 };
                foreach (var field in fields) rule.Parts.Add(new RulePart { Field = field, Text = field == RuleField.固定文本 ? ":" : "" });
                settings.Rules.Add(rule);
            }
            return settings;
        }
        internal void Validate()
        {
            NumberTextColor=NumberTextColor??DefaultNumberTextColor; SectionTextColor=SectionTextColor??DefaultSectionTextColor; WireColorTextColor=WireColorTextColor??DefaultWireColorTextColor;
            foreach (var color in new[] { NumberTextColor, SectionTextColor, WireColorTextColor })
                if (color.HasValue && color.Value != -16002 && (color.Value < 0 || color.Value > 255))
                    throw new InvalidDataException("文字颜色应为随图层或 0–255。");
            foreach (var height in new[] { NumberTextHeight, SectionTextHeight, WireColorTextHeight })
                if (double.IsNaN(height) || double.IsInfinity(height) || height <= 0 || height > 100)
                    throw new InvalidDataException("文字大小应为大于 0 且不超过 100 mm。");
            if (Version != 1 || TargetProperty <= 0 || TargetIndex < 0 || BetweenEndpoints == null || Rules == null || Rules.Count != 6) throw new InvalidDataException("规则配置版本、目标属性或规则数量无效。");
            foreach (NamingMode mode in Enum.GetValues(typeof(NamingMode)))
            {
                var rules = Rules.Where(r => r != null && r.Mode == mode).ToArray();
                if (rules.Length != 1 || rules[0].Parts == null || rules[0].Parts.Count == 0 || rules[0].Parts.Count > 128) throw new InvalidDataException("每种命名规则须有一组非空模板。");
                foreach (var part in rules[0].Parts)
                    if (part == null || !Enum.IsDefined(typeof(RuleField), part.Field) || part.Width < 0 || part.Width > 256 || part.Fill < 0 || part.Fill > 9) throw new InvalidDataException("模板属性无效：最少位数应为 0–256，填充数字应为 0–9。");
            }
        }
        internal static string UserPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyWireNumber", "naming-v1.xml"); } }
        internal static NamingSettings Load(string path)
        {
            if (!File.Exists(path)) return Defaults();
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1048576 }))
            {
                var settings = (NamingSettings)new XmlSerializer(typeof(NamingSettings)).Deserialize(reader);
                settings.Validate(); return settings;
            }
        }
        internal void Save(string path)
        {
            Validate(); path = Path.GetFullPath(path); Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { new XmlSerializer(typeof(NamingSettings)).Serialize(stream, this); stream.Flush(true); }
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
