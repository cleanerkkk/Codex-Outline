using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
namespace SideRead {
 public class ToolLabel {public string id,label;public override string ToString(){return label;}}
 public class MoreData{public int seq,serial;public ToolLabel[] logs;public string body;public bool masked,clipped;}
 internal interface IRecordSource {
  int Serial{get;}
  event Action<MoreData> Response;
  int Request(int serial,string mode,string id,bool raw);
 }
 // Parent and child share only inherited, private stdin/stdout. No network,
 // shell, saved transcript or process-global named endpoint.
 internal sealed class RecordPacket {
  public string action{get;set;} public string mode{get;set;} public string id{get;set;} public string status{get;set;}
  public int serial{get;set;} public int seq{get;set;} public int x{get;set;} public int y{get;set;} public int w{get;set;} public int h{get;set;}
  public float scale{get;set;}
  public bool dark{get;set;} public bool allowed{get;set;} public bool raw{get;set;}
  public MoreData result{get;set;}
  internal static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=128*1024*1024,RecursionLimit=32};}
  internal static StreamReader Reader(Stream s){return new StreamReader(s,new UTF8Encoding(false),false,16384);}
  internal static StreamWriter Writer(Stream s){return new StreamWriter(s,new UTF8Encoding(false),16384){AutoFlush=true};}
 }
}
