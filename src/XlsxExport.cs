using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Xml;

namespace EasyWireNumber
{
    internal static class XlsxExport
    {
        const string S="http://schemas.openxmlformats.org/spreadsheetml/2006/main", R="http://schemas.openxmlformats.org/officeDocument/2006/relationships", P="http://schemas.openxmlformats.org/package/2006/relationships", T="http://schemas.openxmlformats.org/package/2006/content-types";
        static void Part(ZipArchive zip,string name,Action<XmlWriter> write){using(var stream=zip.CreateEntry(name).Open())using(var x=XmlWriter.Create(stream)){write(x);}}
        static void Element(XmlWriter x,string ns,string name,params string[] attributes){x.WriteStartElement(name,ns);for(int i=0;i<attributes.Length;i+=2)x.WriteAttributeString(attributes[i],attributes[i+1]);x.WriteEndElement();}
        static string Column(int index){string s="";for(int n=index+1;n>0;n=(n-1)/26)s=(char)('A'+(n-1)%26)+s;return s;}
        internal static void Write(string path,IEnumerable<string[]> rows)
        {
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(file,ZipArchiveMode.Create))
                {
                    Part(zip,"[Content_Types].xml",x=>{x.WriteStartElement("Types",T);Element(x,T,"Default","Extension","rels","ContentType","application/vnd.openxmlformats-package.relationships+xml");Element(x,T,"Default","Extension","xml","ContentType","application/xml");Element(x,T,"Override","PartName","/xl/workbook.xml","ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");Element(x,T,"Override","PartName","/xl/worksheets/sheet1.xml","ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");x.WriteEndElement();});
                    Part(zip,"_rels/.rels",x=>{x.WriteStartElement("Relationships",P);Element(x,P,"Relationship","Id","rId1","Type",R+"/officeDocument","Target","xl/workbook.xml");x.WriteEndElement();});
                    Part(zip,"xl/workbook.xml",x=>{x.WriteStartElement("workbook",S);x.WriteStartElement("sheets",S);x.WriteStartElement("sheet",S);x.WriteAttributeString("name","线号预览");x.WriteAttributeString("sheetId","1");x.WriteAttributeString("r","id",R,"rId1");x.WriteEndElement();x.WriteEndElement();x.WriteEndElement();});
                    Part(zip,"xl/_rels/workbook.xml.rels",x=>{x.WriteStartElement("Relationships",P);Element(x,P,"Relationship","Id","rId1","Type",R+"/worksheet","Target","worksheets/sheet1.xml");x.WriteEndElement();});
                    Part(zip,"xl/worksheets/sheet1.xml",x=>{x.WriteStartElement("worksheet",S);x.WriteStartElement("sheetData",S);int n=0;foreach(var row in rows){if(++n>1048576 || row.Length>16384)throw new InvalidDataException("超出 Excel 工作表容量。");x.WriteStartElement("row",S);x.WriteAttributeString("r",XmlConvert.ToString(n));for(int i=0;i<row.Length;i++){string text=row[i]??"";if(text.Length>32767)throw new InvalidDataException("单元格文本超长："+Column(i)+n);x.WriteStartElement("c",S);x.WriteAttributeString("r",Column(i)+XmlConvert.ToString(n));x.WriteAttributeString("t","inlineStr");x.WriteStartElement("is",S);x.WriteStartElement("t",S);x.WriteAttributeString("xml","space","http://www.w3.org/XML/1998/namespace","preserve");x.WriteString(text);x.WriteEndElement();x.WriteEndElement();x.WriteEndElement();}x.WriteEndElement();}x.WriteEndElement();x.WriteEndElement();});
                }
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
