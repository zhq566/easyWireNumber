using System;
using System.Collections.Generic;
using System.Linq;
using Eplan.EplApi.DataModel;

namespace EasyWireNumber
{
    // Only use unambiguous generated connections. Never infer endpoints from nearby symbols.
    internal sealed class EndpointIndex
    {
        readonly Dictionary<ConnectionDefinitionPoint, Connection> map = new Dictionary<ConnectionDefinitionPoint, Connection>();
        public EndpointIndex(Project project, IEnumerable<ConnectionDefinitionPoint> requested)
        {
            var wanted = new HashSet<ConnectionDefinitionPoint>(requested);
            if(wanted.Count==0)return;
            foreach (var connection in new DMObjectsFinder(project).GetConnections(null))
            {
                foreach (var point in connection.ConnectionDefPoints.Distinct())
                {
                    if (!wanted.Contains(point)) continue;
                    if (map.ContainsKey(point)) map[point] = null;
                    else map.Add(point, connection);
                }
            }
        }
        internal Connection Unique(ConnectionDefinitionPoint point)
        {
            Connection c; return map.TryGetValue(point,out c)?c:null;
        }
        internal bool Display(ConnectionDefinitionPoint point,out string source,out string target)
        {
            source=target=string.Empty;
            Connection c;
            if(!map.TryGetValue(point,out c)||c==null)return false;
            var a=c.StartPin; var b=c.EndPin; string first=EndpointName(c.StartSymbolReference as Function,a?.Name),last=EndpointName(c.EndSymbolReference as Function,b?.Name);
            source=EndpointLabel(c.StartSymbolReference as Function,first);
            target=EndpointLabel(c.EndSymbolReference as Function,last);
            return DisplayValues.EmptyPin(a!=null,first) || DisplayValues.EmptyPin(b!=null,last);
        }
        internal static string EndpointName(Function function,string pin)
        {
            if(!string.IsNullOrWhiteSpace(pin) || function==null)return pin;
            // Function-specific identifying element: terminal, plug pin or connection point designation.
            return WireManagerForm.OptionalText(function.Properties[20032]);
        }
        static string EndpointLabel(Function function,string pin)
        {
            string device=function==null?null:WireManagerForm.OptionalText(function.Properties[20008]);
            return DisplayValues.EndpointText(device,pin);
        }
        internal static string PotentialName(Connection connection)
        {
            var potential = connection?.PotentialDefinitions?.FirstOrDefault();
            return potential == null ? null : WireManagerForm.OptionalText(potential.Properties[(int)RuleField.电位]);
        }

        static bool IsPlcTerminal(Function function)
        {
            var terminal = function as Eplan.EplApi.DataModel.EObjects.Terminal;
            var definition = terminal?.FunctionDefinition;
            return definition != null && (int)definition.Category == 300 && (int)definition.Group == 1;
        }

        public string Preview(ConnectionDefinitionPoint point, NamingSettings settings, bool io, bool sourceOnly, Func<RuleField,string> counter, out string target)
        {
            target = null;
            Connection c;
            if (!map.TryGetValue(point, out c) || c == null) return null;
            var a = c.StartSymbolReference as Function;
            var b = c.EndSymbolReference as Function;
            var rule=settings.Get(io ? NamingMode.Plc : sourceOnly ? NamingMode.SplitEndpoints : NamingMode.SourceTarget);
            Func<Function,string,string> render=(f,pin)=> f==null ? null : rule.Render(field=>{
                string value;
                if(field==RuleField.连接点) value=pin;
                else if((int)field<1000) value=counter(field);
                else if(field==RuleField.电位) value=PotentialName(c);
                else if((int)field>=31000 || field==RuleField.页号 || field==RuleField.行号 || field==RuleField.列号) value=WireManagerForm.OptionalText(point.Properties[(int)field]);
                else value=WireManagerForm.OptionalText(f.Properties[(int)field]);
                return string.IsNullOrWhiteSpace(value) ? null : value;
            });
            string first=EndpointName(a,c.StartPin?.Name);
            string last=EndpointName(b,c.EndPin?.Name);
            if(io)
            {
                var candidates=new List<string>();
                if (IsPlcTerminal(a)) candidates.Add(render(a, first));
                if (IsPlcTerminal(b)) candidates.Add(render(b, last));
                var distinct=candidates.Distinct().ToArray(); return distinct.Length==1 && !string.IsNullOrWhiteSpace(distinct[0]) ? distinct[0] : null;
            }
            string source=render(a,first); target=render(b,last);
            if(string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(target)) return null;
            return sourceOnly ? source : source+settings.BetweenEndpoints+target;
        }
    }
}
