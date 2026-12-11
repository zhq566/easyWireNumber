using System;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;

namespace EasyWireNumber
{
    internal sealed class TargetDescription
    {
        readonly string original;
        readonly bool multilingual;
        internal readonly int Id, Index;
        internal readonly string Neutral;
        TargetDescription(int id,int index,bool multi,string raw,string text) { Id=id; Index=index; multilingual=multi; original=raw; Neutral=text; }
        internal static TargetDescription Read(ConnectionDefinitionPoint point,int id=31009,int index=0)
        {
            if(id==31011 || id==31002 || id==31003 || id==31004 || (id>=31051 && id<=31056) || id==31059) throw new InvalidOperationException("目标属性与表格的独立写回字段重叠："+id);
            var property=index>0 ? point.Properties[id,index] : point.Properties[id];
            if(ReferenceEquals(property,null)) throw new InvalidOperationException("目标属性不可用："+id);
            var def=property.Definition;
            if(def.IsReadOnly || def.IsInternal || def.IsNamePart || def.IsIndexed!=(index>0)) throw new InvalidOperationException("目标属性只读、受限或索引设置不匹配："+id);
            bool multi=def.Type==PropertyDefinition.PropertyType.MultilangString;
            if(!multi && def.Type!=PropertyDefinition.PropertyType.String) throw new InvalidOperationException("目标属性不是文本或多语言文本："+id);
            if(property.IsEmpty) return new TargetDescription(id,index,multi,"","");
            if(!multi) {string s=property.ToString()??""; return new TargetDescription(id,index,false,s,s);}
            var value=property.ToMultiLangString(); return new TargetDescription(id,index,true,value.GetAsString(),value.GetString(ISOCode.Language.L___)??"");
        }
        internal void VerifyLocked(ConnectionDefinitionPoint point)
        {
            if(Read(point,Id,Index).original!=original)throw new InvalidOperationException("目标属性已被修改，请重新读取："+Id);
        }
        internal void UpdateLocked(ConnectionDefinitionPoint point,string target)
        {
            if(target==Neutral)return;
            VerifyLocked(point);
            if(multilingual)
            {
                var merged=new MultiLangString(); if(!string.IsNullOrEmpty(original))merged.SetAsString(original); merged.AddString(ISOCode.Language.L___,target);
                if(Index>0)point.Properties[Id,Index]=merged; else point.Properties[Id]=merged;
                if(Read(point,Id,Index).original!=merged.GetAsString()) throw new InvalidOperationException("多语言目标属性写入校验失败："+Id);
            }
            else {if(Index>0)point.Properties[Id,Index]=target; else point.Properties[Id]=target;}
            if(Read(point,Id,Index).Neutral!=target) throw new InvalidOperationException("目标属性写入后与预览不一致："+Id);
        }
    }
}
