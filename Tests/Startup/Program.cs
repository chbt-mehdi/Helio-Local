using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.Emit;
using System.Reflection;
var opcodes=typeof(OpCodes).GetFields().Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)).ToDictionary(o=>(ushort)o.Value);
using var pe=new PEReader(File.OpenRead(args[0]));
var md=pe.GetMetadataReader();
var dashboard=md.TypeDefinitions.Select(md.GetTypeDefinition).Single(t=>md.GetString(t.Name)=="Dashboard");
var init=dashboard.GetMethods().Select(md.GetMethodDefinition).Single(m=>md.GetString(m.Name)==".cctor");
var bytes=pe.GetMethodBody(init.RelativeVirtualAddress).GetILBytes();
bool folderReady=false,broken=false;
for(int i=0;i<bytes.Length;){
 int op=bytes[i++];if(op==254)op=65280+bytes[i++];
 var code=opcodes[(ushort)op];
 if(code.OperandType==OperandType.InlineField){
   var name=md.GetString(md.GetFieldDefinition((FieldDefinitionHandle)MetadataTokens.Handle(BitConverter.ToInt32(bytes,i))).Name);
   Console.WriteLine(code.Name+" "+name);
   if(name=="folder"){if(code==OpCodes.Stsfld)folderReady=true;else if(!folderReady)broken=true;}
 }
 i+=code.OperandType switch{OperandType.InlineNone=>0,OperandType.ShortInlineI or OperandType.ShortInlineVar or OperandType.ShortInlineBrTarget=>1,OperandType.InlineI8 or OperandType.InlineR=>8,OperandType.InlineVar=>2,_=>4};
}
Console.WriteLine(broken?"FAIL: folder read before assignment":"OK: paths initialized in order");
return broken?1:0;
