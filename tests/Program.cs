using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

var dll=Assembly.LoadFrom(Path.GetFullPath(args[0]));
var version=dll.GetName().Version!.ToString(3);
var correct=dll.GetType("Burst")!.GetMethod("Correct",BindingFlags.Static|BindingFlags.NonPublic)!
    .CreateDelegate<Func<string,int,(string Text,int Language)>>();
var suggest=dll.GetType("Live")!.GetMethod("Suggest")!.CreateDelegate<Func<string,int,bool,string>>();
const string en="qwertyuiop[]asdfghjkl;'zxcvbnm,.`";
const string ru="йцукенгшщзхъфывапролджэячсмитьбюё";
var cases=new Dictionary<string,List<(string input,string expected)>>();
void Add(string name,string input,string? target=null)
{
    if(!cases.TryGetValue(name,out var list)) cases.Add(name,list=new());
    list.Add((input,target??input));
}
foreach(var (lang,alphabet,other) in new[]{("ru",ru,en),("en",en,ru)})
{
    int i=0;
    foreach(var line in File.ReadLines(lang+".txt"))
    {
        var w=line.Split(' ')[0];
        if(w.Length is <3 or >24 || !w.All(c=>char.IsLetter(c)&&alphabet.Contains(c))) continue;
        var wrong=new string(w.Select(c=>other[alphabet.IndexOf(c)]).ToArray());
        var mixed=new string(w.Select((c,n)=>n%2==0?c:wrong[n]).ToArray());
        Add("unchanged",w+" ");
        Add("layout",wrong+" ",w+" ");
        Add("mixed",mixed+" ",w+" ");
        Add("mixed-punctuation",mixed+"! ",w+"! ");
        Add("mixed-comma",mixed+", ",w+", ");
        Add("prefix",w);
        if(i++<5000)
        {
            Add("typed-correct",w+", ",w+", ");
            Add("typed-mixed",mixed+", ",w+", ");
            Add("url","https://"+w+".example/"+wrong);
            Add("mail",wrong+"@example.org");
            Add("url-partial", "https://"+wrong);
            Add("mail-partial", "user@"+wrong);
            Add("inline","text `"+wrong+" "+wrong+"`");
            Add("paths",@"C:\src\"+wrong+".cs");
            Add("identifier",wrong+"_id");
            Add("code","const "+wrong+" = true");
            Add("code","if ("+w+") return "+wrong+" ");
            Add("command","git checkout "+wrong+" ");
            Add("backticks","`"+wrong+"` ");
            Add("typo",w[..1]+w[2]+w[1]+w[3..]+" ");
        }
    }
}
foreach(var item in File.ReadLines("tests/phrases.tsv"))
{
    var t=item.Split('\t');
    Add("phrases",t[0],t[1]);
}
if(args.Contains("--context"))
{
    cases.Clear();
    foreach(var item in File.ReadLines("tests/context.tsv"))
    {
        var t=item.Split('\t');
        Add(t[0]==t[1]?"preserve":"resolve",t[0],t[1]);
    }
}
if(args.Contains("--switches"))
{
    cases.Clear();
    foreach(var (prior,target) in new[]{("дай мне ","руку"),("come ","here"),("свет ","луны"),
        ("my ","keys"),("вымой ","руки"),("fresh ","herb"),("для ","рук"),("love ","her")})
    {
        for(int mask=1;mask<(1<<target.Length)-1;mask++)
        {
            string mixed=new(target.Select((c,i)=>(mask&(1<<i))==0 ? c :
                en.Contains(c)?ru[en.IndexOf(c)]:en[ru.IndexOf(c)]).ToArray());
            foreach(var end in new[]{" ",", ","?! "})
            {
                Add("batch",prior+mixed+end,prior+target+end);
                Add("typed-switch",prior+mixed+end,prior+target+end);
            }
        }
    }
    foreach(var (input,target) in new[]{("как дела&!","как дела?!"),("ghbdtn%!!","привет?!!"),
        ("как дела&&","как дела??"),("за чnо, ","за что, "),("слышал пhо, ","слышал про, "),
        ("чnо, ","чтоб "),("пhо, ","проб "),("д;о, ","джоб ")})
        Add("marks",input,target);
    foreach(var s in new[]{"50%%","R&&D","hello?!","https://example.org/a?x=1&&","foo@example.org?!",
        "дай мне hereafter ","git checkout ghbdtn?!","как дела?!","как дела!!!","x && y","дай мне HERE "})
        Add("preserve",s);
}
if(args.Contains("--typos"))
{
    cases.Clear();
    foreach(var (lang,alphabet,other) in new[]{("ru",ru,en),("en",en,ru)})
    {
        int i=0;
        foreach(var line in File.ReadLines(lang+".txt"))
        {
            var w=line.Split(' ')[0];
            if(w.Length is <5 or >14 || !w.All(c=>char.IsLetter(c)&&alphabet.Contains(c))) continue;
            string wrong=new(w.Select(c=>other[alphabet.IndexOf(c)]).ToArray());
            if(!wrong.All(char.IsLetter)) continue;
            int n=1+i%(w.Length-2);
            if(w[n]!=w[n+1])
            {
                Add(lang+"-swap",wrong[..n]+wrong[n+1]+wrong[n]+wrong[(n+2)..]+" ",w+" ");
                Add("same-layout",w[..n]+w[n+1]+w[n]+w[(n+2)..]+" ");
            }
            int k=other.IndexOf(wrong[n]);
            int next=k+(k is 9 or 20 or 29 ? -1 : 1);
            Add(lang+"-near",wrong[..n]+other[next]+wrong[(n+1)..]+" ",w+" ");
            Add("same-layout",w[..n]+alphabet[next]+w[(n+1)..]+" ");
            if(++i==1000) break;
        }
    }
    foreach(var (s,t) in new[]{("ghbdte ","привет "),("Ghbdte!","Привет!"),("ghbdnt ","привет "),
        ("руддщщ ","hello "),("руддш ","hello "),("цштвщыц ","windows "),("ghbdte&","привет?")})
        Add("examples",s,t);
    foreach(var s in new[]{"git checkout ghbdte ","ghbdte.ru ","user@ghbdte.org ","ghbdte_id ",
        "https://ghbdte.com ","привеу ","hello ","привет ","GhBdte ","GHBDTE ","ghbdte123 ","ghbdte.txt "})
        Add("guard",s);
}
if(args.Contains("--lengths"))
{
    cases.Clear();
    foreach(var (lang,alphabet,other) in new[]{("ru",ru,en),("en",en,ru)})
    {
        int i=0;
        foreach(var line in File.ReadLines(lang+".txt"))
        {
            var w=line.Split(' ')[0];
            if(w.Length is <6 or >13 || !w.All(c=>char.IsLetter(c)&&alphabet.Contains(c))) continue;
            string wrong=new(w.Select(c=>other[alphabet.IndexOf(c)]).ToArray());
            if(!wrong.All(char.IsLetter)) continue;
            int n=1+i%(w.Length-2);
            Add(lang+"-missing",wrong.Remove(n,1)+" ",w+" ");
            Add(lang+"-double",wrong.Insert(n,wrong[n].ToString())+" ",w+" ");
            Add(lang+"-extra",wrong.Insert(n,other[(i+7)%9].ToString())+" ",w+" ");
            Add("same-layout",w.Remove(n,1)+" ");
            Add("same-layout",w.Insert(n,w[n].ToString())+" ");
            if(++i==1000) break;
        }
    }
    foreach(var (input,expected) in new[]{("ghbdn ","привет "),("ghbbdtn!","привет!"),
        ("Ghbdn?!","Привет?!"),("руддщщ ","hello "),("цштвщццы ","windows "),
        ("текст ghbdn ghbbdtn ","текст привет привет ")}) Add("examples",input,expected);
    foreach(var s in new[]{"git checkout ghbdn ","ghbdn.ru ","ghbbdtn@example.org ","ghbdn_id ",
        "https://ghbdn.com ","привт ","hello ","привет ","GhBdn ","GHBDN ","ghbdn123 ","ghbdn.txt "})
        Add("guard",s);
}
if(args.Contains("--starts"))
{
    cases.Clear();
    foreach(var (subject,verbs) in new[]{
        ("ты","пишешь хочешь можешь знаешь будешь думаешь видишь любишь"),
        ("мы","пишем хотим можем знаем будем думаем видим любим"),
        ("вы","пишете хотите можете знаете будете думаете видите любите"),
        ("он","пишет хочет может знает будет думает видит любит")})
    foreach(var verb in verbs.Split())
    {
        string Flip(string word)=>new(word.Select(c=>en[ru.IndexOf(c)]).ToArray());
        var lead=Flip(subject);
        Add("both",lead+" "+Flip(verb)+" ",subject+" "+verb+" ");
        Add("typed-start",lead+" "+Flip(verb)+" ",subject+" "+verb+" ");
        Add("after-switch",char.ToUpperInvariant(lead[0])+lead[1..]+" "+verb+"?",
            char.ToUpperInvariant(subject[0])+subject[1..]+" "+verb+"?");
    }
    foreach(var text in new[]{"vs code ","VS Code ","vs studio ","ns lookup ","ns record ","ds store ",
        "jy park ","z index ","vs ","ns ","мы пишем ","он знает ","vs 2026 ","ns example.org ","git checkout vs "})
        Add("preserve",text);
}
if(args.Contains("--everyday"))
{
    cases.Clear();
    foreach(var line in File.ReadLines("tests/everyday.tsv"))
    {
        var t=line.Split('\t');
        string category=t.Length==1?"keep":"fix";
        Add(category,t[0],t[^1]);
        Add("typed-"+category,t[0],t[^1]);
    }
}
var stats=new List<object>();
using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
foreach(var (name,list) in cases)
{
    foreach(var (input,target) in list) hash.AppendData(Encoding.UTF8.GetBytes(name+"\t"+input+"\t"+target+"\n"));
    string Evaluate(string s)
    {
        if(name.StartsWith("typed-"))
        {
            string seen="";
            foreach(char c in s) seen=correct(seen+c,0).Text;
            return seen;
        }
        if(name!="prefix") return correct(s,0).Text;
        for(int i=3;i<s.Length;i++) if(suggest(s[..i],0,false)!=s[..i]) return "#early";
        return s;
    }
    foreach(var row in list.Take(200)) Evaluate(row.input);
    var examples=new List<string>();
    long alloc=GC.GetAllocatedBytesForCurrentThread();
    var timer=Stopwatch.StartNew();
    int errors=0;
    foreach(var (input,target) in list)
    {
        var got=Evaluate(input);
        if(got==target) continue;
        errors++;
        if(examples.Count<6) examples.Add(input+" -> "+got+" (expected "+target+")");
    }
    timer.Stop();
    long bytes=GC.GetAllocatedBytesForCurrentThread()-alloc;
    Console.WriteLine($"{name,-20} {errors,6}/{list.Count} errors {timer.Elapsed.TotalMilliseconds:F0} ms");
    stats.Add(new {name,total=list.Count,errors,ms=Math.Round(timer.Elapsed.TotalMilliseconds,2),bytes,examples});
}
var result=new {version,corpus=Convert.ToHexString(hash.GetHashAndReset()),total=cases.Values.Sum(x=>x.Count),stats};
File.WriteAllText(args[1],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));

