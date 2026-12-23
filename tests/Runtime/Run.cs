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
    string[] uses=meta.MemberReferences.Select(t=>meta.GetString(meta.GetMemberReference(t).Name)).ToArray();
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
Require(C.Supported(),"game and SMAPI binaries recognized");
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
static class Other { public static void Fake() {} }
