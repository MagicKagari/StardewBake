using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.Xna.Framework;
using SkiaSharp;
using StardewBake;
using StardewModdingAPI;
using C = StardewBake.PngReuse;
using Cecil = Mono.Cecil;

if (args.Length is < 1 or > 2)
    throw new ArgumentException("Expected the release DLL and an optional PyTK Lite DLL.");
string modPath = Path.GetFullPath(args[0]);
string pyPath = args.Length == 2 ? Path.GetFullPath(args[1]) : null;
AppDomain.CurrentDomain.AssemblyResolve += (_, e) => new AssemblyName(e.Name).Name == "MonoMod.Common"
    ? Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"MonoMod.Common.dll")) : null;
var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"PngTest-" + Guid.NewGuid().ToString("N"))).FullName;
Environment.CurrentDirectory = dir;
var mods = Directory.CreateDirectory(Path.Combine(dir,"Mods")).FullName;
var file = new FileInfo(Path.Combine(mods,"new-asset.png"));
void Require(bool ok, string what)
{
    if (!ok) throw new Exception(what);
    Console.WriteLine("ok " + what);
}
using (var pe = new PEReader(File.OpenRead(modPath)))
{
    var meta=pe.GetMetadataReader();
    string[] types=meta.TypeDefinitions.Select(t=>meta.GetString(meta.GetTypeDefinition(t).Name)).ToArray();
    string Parent(EntityHandle h) => h.Kind==HandleKind.TypeReference ? meta.GetString(meta.GetTypeReference((TypeReferenceHandle)h).Name) : "";
    // Only two exact members are exempt: the lock statement, and the disk cache removing its own index.
    string[] uses=meta.MemberReferences.Select(t=>meta.GetMemberReference(t)).Select(m=>(Type:Parent(m.Parent),Name:meta.GetString(m.Name)))
        .Where(m=>m is not (("Monitor","Exit") or ("File","Delete"))).Select(m=>m.Name).ToArray();
    var refs=meta.TypeReferences.Select(t=>meta.GetTypeReference(t)).Select(t=>meta.GetString(t.Namespace)+"."+meta.GetString(t.Name)).ToArray();
    Require(meta.GetString(meta.GetAssemblyDefinition().Name)=="StardewBake" && types.Contains("ModEntry")
        && !types.Intersect(new[]{"Probe","Checks","TraceLog","StartupHook","Tests"}).Any(),"release PE has standalone entry point");
    Require(!refs.Any(s=>s.StartsWith("System.Net") || s.StartsWith("System.Diagnostics.Process")
            || s.EndsWith(".SaveGame") || s.EndsWith(".Texture2D") || s.EndsWith(".LoadGameMenu") || s.EndsWith(".GameRunner"))
        && !uses.Intersect(new[]{"Exit","ExitToTitle","GetEnvironmentVariable","SetEnvironmentVariable","receiveLeftClick",
            "WriteAllText","AppendAllText","WriteAllBytes","WriteAllLines","StartProcess","Save","Delete","SetData","GetData"}).Any(),
        "release PE references no probe, input, exit, network, save or GPU operations");
}
byte[] Encode(byte red,int width=35,int height=33)
{
    using var b = new SKBitmap(width,height);
    b.Erase(new SKColor(red,10,20,255));
    b.SetPixel(2,1,SKColors.Transparent);
    b.SetPixel(1,2,new SKColor(123,34,56,177));
    using var data = b.Encode(SKEncodedImageFormat.Png,100);
    return data.ToArray();
}
var first = Encode(201);
var second = Encode(202);
int n = Math.Max(first.Length,second.Length);
Array.Resize(ref first,n);
Array.Resize(ref second,n);
File.WriteAllBytes(file.FullName, first);
var method = AccessTools.Method(typeof(IMod).Assembly.GetType("StardewModdingAPI.Framework.ContentManagers.ModContentManager",true),"LoadRawImageData");
var manager = FormatterServices.GetUninitializedObject(method.DeclaringType);
IRawTextureData Read(FileInfo source=null,bool raw=true) => (IRawTextureData)method.Invoke(manager,new object[]{source??file,raw});
if (pyPath != null)
{
    var py = Assembly.LoadFrom(pyPath).GetType("PyTKLite.PyTKLiteMod",true);
    new Harmony("testing.pytk").Patch(method,postfix:new HarmonyMethod(AccessTools.Method(py,"LoadRawImageData")));
}
var reference = Read();
bool multiplayer = false;
var log = new List<string>();
var config = new ModConfig();
Require(config.Valid && config.Enabled && config.CacheSizeMiB==64 && config.EnableStartup && !config.LogStats
    && !new ModConfig{CacheSizeMiB=0}.Valid && !new ModConfig{CacheSizeMiB=257}.Valid,"config defaults and bounds");
var smapi=typeof(IMod).Assembly;
Console.WriteLine($"SMAPI {smapi.GetName().Version} decoder {DecoderCode.Fingerprint(smapi)}");
Require(C.Supported(),"game and SMAPI binaries recognized");

// Edited copies of SMAPI stand in for future releases.
Assembly Edited(string name, Action<Cecil.TypeDefinition,Cecil.TypeDefinition> edit)
{
    using var module=Cecil.ModuleDefinition.ReadModule(smapi.Location);
    module.Mvid=Guid.NewGuid();
    module.Assembly.Name.Version=new Version(4,99,0,0);
    edit(module.GetType(method.DeclaringType.FullName),module.GetType(reference.GetType().FullName));
    using var bytes=new MemoryStream();
    module.Write(bytes);
    bytes.Position=0;
    return new System.Runtime.Loader.AssemblyLoadContext(name).LoadFromStream(bytes);
}
Cecil.Cil.Instruction Code(Cecil.TypeDefinition type,string member,Func<Cecil.Cil.Instruction,bool> match) =>
    type.Methods.Single(m=>m.Name==member && (member!=".ctor" || m.Parameters.Count==3)).Body.Instructions.First(match);
Require(DecoderCode.Recognized(Edited("same",(loader,_)=>{
    // Unrelated changes move the metadata tokens.
    loader.Module.Types.Insert(1,new Cecil.TypeDefinition("Added","Type",Cecil.TypeAttributes.Class,loader.Module.TypeSystem.Object));
    loader.Methods.Insert(0,new Cecil.MethodDefinition("Added",Cecil.MethodAttributes.Abstract|Cecil.MethodAttributes.Virtual,loader.Module.TypeSystem.Void));
    loader.Methods[0].IsAbstract=false; loader.Methods[0].Body.GetILProcessor().Emit(Cecil.Cil.OpCodes.Ret);
})),"decoder: new SMAPI build with the same decoder is recognized");
void Unknown(string what,Action<Cecil.TypeDefinition,Cecil.TypeDefinition> edit) =>
    Require(!DecoderCode.Recognized(Edited(what,edit)),"decoder: "+what+" is not recognized");
Unknown("changed constant",(loader,_)=>Code(loader,"LoadRawImageData",i=>i.OpCode==Cecil.Cil.OpCodes.Ldc_I4_1).OpCode=Cecil.Cil.OpCodes.Ldc_I4_2);
Unknown("changed call",(loader,_)=>{
    var red=Code(loader,"LoadRawImageData",i=>i.Operand is Cecil.MethodReference{Name:"get_Red"});
    red.Operand=Code(loader,"LoadRawImageData",i=>i.Operand is Cecil.MethodReference{Name:"get_Blue"}).Operand;
});
Unknown("changed jump",(loader,_)=>{
    var jump=Code(loader,"LoadRawImageData",i=>i.OpCode==Cecil.Cil.OpCodes.Blt_S);
    jump.Operand=((Cecil.Cil.Instruction)jump.Operand).Next;
});
Unknown("changed result constructor",(_,result)=>Code(result,".ctor",i=>i.OpCode==Cecil.Cil.OpCodes.Ldarg_1).OpCode=Cecil.Cil.OpCodes.Ldarg_2);
Unknown("changed result property",(_,result)=>{
    var width=Code(result,"get_Width",i=>i.OpCode==Cecil.Cil.OpCodes.Ldfld);
    width.Operand=Code(result,"get_Height",i=>i.OpCode==Cecil.Cil.OpCodes.Ldfld).Operand;
});
Unknown("renamed decoder",(loader,_)=>loader.Methods.Single(m=>m.Name=="LoadRawImageData").Name="LoadImage");
Unknown("renamed result type",(_,result)=>result.Name="RawTexture");
C.Install(new Harmony("testing.png"),mods,config,()=>multiplayer,(m,l)=>log.Add(m));
Require(C.Current?.Name=="startup",pyPath == null ? "startup with base SMAPI" : "startup with real PyTK Lite postfix");
var a=Read();
a.Data[0]=default;
var b=Read();
var it=C.Current.Seen[file.FullName];
Require(C.Current.Hits==1 && C.Current.Misses==1 && !ReferenceEquals(a.Data,b.Data) && !ReferenceEquals(a,b)
    && a.GetType()==reference.GetType() && a.GetType()==b.GetType(),"fresh concrete wrappers and pixel arrays");
Require(b.Data.SequenceEqual(reference.Data) && b.Data[37].A==0 && b.Data[71].A==177,"odd width, transparent and partial alpha");
b.Data[0]=default;
Require(Read().Data[0].R==201,"hit writes cannot contaminate cached data");
var stamp=File.GetLastWriteTimeUtc(file.FullName);
File.WriteAllBytes(file.FullName,second);
File.SetLastWriteTimeUtc(file.FullName,stamp);
Require(Read().Data[0].R==202 && C.Current.Changes==1 && C.Current.Misses==2,"same-length replacement with old timestamp");
int calls=it.Count;
Read(raw:false);
Require(it.Count==calls,"texture branch bypassed");
var outside=new FileInfo(Path.Combine(dir,"test.png"));
File.WriteAllBytes(outside.FullName,first);
Read(outside);
Require(C.Current.Seen.Count==1,"outside Mods bypassed");
var t=new Thread(()=>Read());
t.Start();t.Join();
Require(it.Count==calls,"worker isolated");
var tiny=new FileInfo(Path.Combine(mods,"tiny.png"));
File.WriteAllBytes(tiny.FullName,Encode(125,5,6));
Read(tiny);Read(tiny);
Require(C.Current.Seen[tiny.FullName].Excluded && C.Current.Hits==2,"tiny bitmap bypass");
C.TitleRendered();
Read();
Require(C.Current==null && it.Pixels==null,"title clears buffers and menu bypasses");
C.ModeChanged(3);
Require(C.Current==null,"ordinary play does not start a cache");
C.ModeChanged(6);
Read();
Require(C.Current.Name=="pre" && C.Current.Misses==1,"pre-world window starts fresh");
C.BeginWorld(out var world);
Require(world.Name=="world" && world.Bytes==0,"world reset");
Read();
C.EndWorld(world,null);
Require(C.Current==null && world.Bytes==0,"world exit clears buffers");
C.ModeChanged(3);
Read();
Require(C.Current.Name=="post" && C.Current.Misses==1,"post-load starts fresh");
C.Reset();
Read();
Require(C.Current==null,"day started bypass");
C.ModeChanged(6);
Read();
Require(C.Current.Misses==1 && C.Current.Hits==0,"second load in the same process");
C.ModeChanged(0);
Require(C.Current==null,"cancel before world");
C.ModeChanged(6);
C.BeginWorld(out world);
C.EndWorld(world,new InvalidOperationException());
C.ModeChanged(3);
Require(C.Current==null,"world error never arms post-load");
C.ModeChanged(6);
multiplayer=true;
Read();
Require(C.Current==null,"multiplayer fallback");
multiplayer=false;
C.ModeChanged(6);
Read();
File.WriteAllBytes(file.FullName,new byte[8]);
bool bad=false;
try{Read();}catch(TargetInvocationException e)when(e.InnerException is InvalidDataException){bad=true;}
File.WriteAllBytes(file.FullName,first);
Require(bad && C.Current==null && Read().Data[0].R==201,"bad image keeps original error, releases handle");
C.ModeChanged(6);
Read();
File.WriteAllBytes(file.FullName, new byte[]{137,80,78,71,13,10,26,10,0});
bad=false;
try{Read();}catch(TargetInvocationException e)when(e.InnerException is InvalidDataException){bad=true;}
File.WriteAllBytes(file.FullName,first);
Require(bad && C.Current==null && Read().Data[0].R==201,"truncated PNG releases hash lease in Harmony finalizer");
var cache=new PixelCache("test",12288);
PixelCache.Item Put(int c,int size=1024)
{
    var item=new PixelCache.Item{Count=c,Last=++cache.Requests};
    cache.Store(item,new Color[size]);
    return item;
}
var one=Put(1);var two=Put(2);var three=Put(3);var next=Put(4);
Require(one.Pixels==null && two.Pixels!=null && three.Pixels!=null && next.Pixels!=null && cache.Peak==12288,"bounded frequency eviction");
Require(Put(1).Pixels==null && cache.Bytes==12288,"cold candidate bypass when full");
Require(Put(2,2048).Pixels==null && cache.Bytes==12288 && two.Pixels!=null,"no partial eviction on failed admission");
Require(Put(3,PixelCache.MaxBytes/4+1).Pixels==null,"large bitmap rejected");
C.ModeChanged(6);
Read();
File.Delete(file.FullName);
bad=false;
try{Read();}catch(TargetInvocationException e)when(e.InnerException is FileNotFoundException){bad=true;}
Require(bad && C.Current==null && log.Last().Contains("Read guard failed"),"deleted file never reuses stale image");
File.WriteAllBytes(file.FullName,first);
new Harmony("testing.png").UnpatchAll("testing.png");
C.Install(new Harmony("testing.second"),mods,new ModConfig{ EnableStartup=false },()=>false,(m,l)=>log.Add(m));
Read();
Require(C.Current==null,"independent startup toggle");
C.ModeChanged(6);
Read();
new Harmony("another.mod").Patch(method,postfix:new HarmonyMethod(typeof(Other),"Fake"));
Read();
Require(C.Current==null && log.Last().Contains("Another mod"),"late incompatible hook disables reuse");
C.ModeChanged(6);
Require(C.Current==null,"disabled state remains inert");
new Harmony("testing.second").UnpatchAll("testing.second");
bad=false;
try { C.Install(new Harmony("testing.third"),mods,config,()=>false,(m,l)=>log.Add(m)); }
catch (InvalidOperationException) { bad=true; }
Require(bad && !Harmony.HasAnyPatches("testing.third") && Read().Data[0].R==201,"unknown initial hook rejected before patching");
new Harmony("another.mod").UnpatchAll("another.mod");

// Disk cache
var harmony=new Harmony("testing.bake");
var bakeConfig=new ModConfig{ BakeImages=true };
C.Install(harmony,mods,bakeConfig,()=>multiplayer,(m,l)=>log.Add(m));
string folder=Path.Combine(dir,"cache"), manifest=Path.Combine(mods,"manifest.json");
string pixelFile=Path.Combine(folder,"pixels.bin"), indexFile=Path.Combine(folder,"index.bin");
void Phase() { C.ModeChanged(0); C.ModeChanged(6); }
void Reopen(bool rebuild=false) { C.Reset(); C.UseStore(folder,rebuild); C.ModeChanged(6); }
void Damage(string target,long at) { using var f=File.Open(target,FileMode.Open); f.Position=at; int v=f.ReadByte(); f.Position=at; f.WriteByte((byte)(v^0x5a)); }
void Replace(byte[] data) { var old=File.GetLastWriteTimeUtc(file.FullName); File.WriteAllBytes(file.FullName,data); File.SetLastWriteTimeUtc(file.FullName,old); }
File.WriteAllText(manifest,"{\"Version\":\"1\"}");
File.WriteAllBytes(file.FullName,first);
C.UseStore(folder,false);
C.ModeChanged(6);
var cold=Read(raw:false);
Require(C.Current.Baked==1 && C.Current.Misses==1 && cold.Data.SequenceEqual(reference.Data),"bake: first texture request decodes and stores");
cold.Data[0]=default;
var warm=Read();
Require(C.Current.Hits==1 && warm.Data.SequenceEqual(reference.Data) && warm.Width==35 && warm.Height==33
    && warm.GetType()==reference.GetType() && !ReferenceEquals(warm.Data,Read(raw:false).Data),"bake: identical private pixels for raw and texture requests");
Reopen();
Require(C.Store.Count==1 && Read().Data.SequenceEqual(reference.Data) && C.Current.Hits==1 && C.Current.Misses==0,"bake: reused by the next launch");
Replace(second);
Require(Read().Data[0].R==201,"bake: same size and date is trusted (documented limit)");
File.WriteAllText(manifest,"{\"Version\":\"2\"}");
Reopen();
Require(Read().Data[0].R==202 && C.Current.Baked==1,"bake: mod update refreshes images even with repeated dates");
File.WriteAllBytes(file.FullName,first);
File.SetLastWriteTimeUtc(file.FullName,DateTime.UtcNow.AddMinutes(-7));
Require(Read().Data[0].R==201 && C.Current.Baked==2,"bake: changed date refreshes one image");
Require(Read().Data[0].R==201 && C.Current.Hits==1,"bake: refreshed image is reused");
long live=C.Store.Bytes;
C.Reset(); C.CloseStore();
Damage(pixelFile,live-9);
Reopen();
Require(Read().Data.SequenceEqual(reference.Data) && C.Store.Damaged==1 && Read().Data.SequenceEqual(reference.Data) && C.Current.Hits==1,"bake: damaged pixels are decoded again");
C.Reset(); C.CloseStore();
Damage(indexFile,20);
Reopen();
Require(C.Store.Count==0 && Read().Data.SequenceEqual(reference.Data),"bake: damaged index starts over");
C.Reset(); C.CloseStore();
using (var f=File.Open(pixelFile,FileMode.Open)) f.SetLength(f.Length-8);
Reopen();
Require(C.Store.Count==0 && Read().Data.SequenceEqual(reference.Data),"bake: truncated pixels start over");
Phase();
Read(tiny);
Require(C.Current.Baked==1,"bake: small images are stored too");
C.CloseStore(); // simulated crash before the index is written
Reopen();
Require(C.Store.Count==1 && Read().Data.SequenceEqual(reference.Data) && Read(tiny).Width==5,"bake: crash keeps the previous index usable");
bool busy=false;
try { BakeStore.Open(folder,mods+"\\","x",false); } catch (IOException) { busy=true; }
Require(busy && Read().Data.SequenceEqual(reference.Data),"bake: second game process cannot open the cache");
Reopen(true);
Require(C.Store.Count==0 && C.Store.Bytes==0 && Read().Data.SequenceEqual(reference.Data),"bake: rebuild empties the cache");
C.Reset(); C.CloseStore();
using (var other=BakeStore.Open(folder,mods+"\\","another decoder",false)) Require(other.Count==0,"bake: another game or SMAPI build starts over");
C.ModeChanged(6); C.UseStore(folder,false);
Read(outside);
var worker=new Thread(()=>Read()); worker.Start(); worker.Join();
Require(C.Current.Requests==0 && C.Store.Count==0,"bake: outside Mods and workers bypassed");
C.Reset();
Read();
Require(C.Current==null && C.Store.Count==0,"bake: inactive outside loading");
C.ModeChanged(6);
Read();
File.Delete(file.FullName);
bad=false;
try{Read(raw:false);}catch(TargetInvocationException e)when(e.InnerException is FileNotFoundException){bad=true;}
Require(bad && C.Store!=null,"bake: missing file keeps the original error");
C.ModeChanged(6);
File.WriteAllBytes(file.FullName,new byte[]{137,80,78,71,13,10,26,10,0});
bad=false;
try{Read(raw:false);}catch(TargetInvocationException e)when(e.InnerException is InvalidDataException){bad=true;}
File.WriteAllBytes(file.FullName,first);
C.ModeChanged(6);
Require(bad && Read().Data.SequenceEqual(reference.Data),"bake: bad image keeps the original error and is not stored");
Phase();
C.CloseStore();
Require(Read().Data.SequenceEqual(reference.Data) && Read().Data.SequenceEqual(reference.Data) && C.Current.Hits==1 && C.Current.Bytes>0,"bake: memory cache takes over without the store");
C.UseStore(folder,false);
new Harmony("another.mod").Patch(method,postfix:new HarmonyMethod(typeof(Other),"Fake"));
Read();
Require(C.Current==null && log.Last().Contains("Another mod"),"bake: late incompatible hook disables reuse");
C.CloseStore();

string[] Outside() => Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Where(f=>!f.StartsWith(folder+"\\"))
    .OrderBy(f=>f).Select(f=>f+File.GetLastWriteTimeUtc(f).Ticks+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).ToArray();
new Harmony("another.mod").UnpatchAll("another.mod");
C.Install(new Harmony("testing.bake"),mods,bakeConfig,()=>false,(m,l)=>log.Add(m));
var beforeBake=Outside();
C.UseStore(folder,true); C.ModeChanged(6); Read(); Read(tiny); C.Reset();
C.UseStore(folder,false); C.ModeChanged(6); Read(); C.Reset(); C.CloseStore();
Require(beforeBake.SequenceEqual(Outside()) && Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(f=>f)
    .SequenceEqual(new[]{"index.bin","pixels.bin"}),"bake: writes only its own two files");

C.BeginNight();
Require(C.Current==null,"night: inactive without the disk cache");
C.UseStore(folder,false);
C.BeginNight();
var night=C.Current;
Require(night?.Name=="night" && Read().Data.SequenceEqual(reference.Data) && night.Hits==1,"night: reads the disk cache");
C.BeginNight();
Require(ReferenceEquals(C.Current,night),"night: saving keeps the open phase");
C.ModeChanged(3);
Require(ReferenceEquals(C.Current,night),"night: unaffected by the playing mode");
C.Reset();
Read();
Require(C.Current==null && night.Requests==1,"night: day start closes it");
C.ModeChanged(6);
C.BeginNight();
C.ModeChanged(0);
Require(C.Current==null,"night: return to title closes it");
C.Install(new Harmony("testing.bake"),mods,new ModConfig{ EnableStartup=false },()=>true,(m,l)=>log.Add(m));
C.BeginNight();
Require(C.Current==null && C.Store!=null,"night: multiplayer bypassed");
C.CloseStore();

var random=new Random(7);
int rejected=0;
for (int round=0;round<4000;round++)
{
    var source=new Color[random.Next(1,900)];
    int shades=random.Next(1,6), width=random.Next(1,40);
    for (int k=0;k<source.Length;k++)
        source[k]=k>=width && random.Next(3)>0 ? source[k-width] : new Color((uint)random.Next(shades)*0x01234567u);
    var packed=PixelCodec.Pack(source);
    if (!PixelCodec.Unpack(packed,source.Length).SequenceEqual(source)) throw new Exception("codec mismatch");
    packed[random.Next(packed.Length)]^=(byte)random.Next(1,256);
    try { PixelCodec.Unpack(packed.AsSpan(0,random.Next(packed.Length/4+1)*4),source.Length); }
    catch (InvalidDataException) { rejected++; }
}
Require(rejected>1000,"bake: codec round trips and rejects damaged data safely");
static class Other { public static void Fake() {} }
