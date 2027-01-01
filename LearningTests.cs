using System.IO;
using System.Text;

static class LearningTests
{
    internal static int Run()
    {
        int count=0;
        void Require(bool ok,string name)
        {
            if(!ok) throw new Exception("Learning: "+name);
            count++;
        }
        var previous=Preferences.Current;
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".dat");
        var store=new Feedback(file);
        try
        {
            var phrase=Phrase.From("дай мне ");
            Require(phrase.Suggest("here",2,true)=="руку","context");
            Require(phrase.Suggest("here",2,false)=="here","incomplete");
            Require(Phrase.From("come ").Suggest("руку",-1,true)=="here","English");
            Require(Phrase.From("come. ").Suggest("руку",0,true)=="руку","punctuation");
            Require(Phrase.From("come\n").Suggest("руку",0,true)=="руку","newline");
            Require(phrase.Suggest("HERE",2,true)=="HERE","upper");
            Preferences.Current=previous with {Contextual=false};
            Require(phrase.Suggest("here",2,true)=="here","disabled");
            Preferences.Current=previous;
            store.Record(store.Ticket("here"),true);
            Require(!File.Exists(file) && store.Decision("here")==0,"opt-in");
            store.Enable(true);
            foreach(string refused in new[]{"user@site","hello there","a","1234","дата1","my_path","https://example.test"})
                Require(store.Ticket(refused)==null,"not a single word");
            var ticket=store.Ticket("here");
            store.Record(ticket,true);
            Require(store.Counts==(0,0,1) && store.Decision("HERE")==1,"one example");
            store.Record(ticket,true);
            Require(store.Counts==(1,0,0),"two examples");
            var neutral=default(Phrase);
            Require(neutral.Suggest("here",0,true,store)=="руку","apply");
            Require(neutral.Suggest("here",0,false,store)=="here","wait");
            Require(neutral.Suggest("here!",0,false,store)=="руку!","delimiter");
            Require(neutral.Suggest("hereafter",0,true,store)=="hereafter","longer word");
            Personal.Set("here");
            Require(neutral.Suggest("here",0,true,store)=="here","dictionary wins");
            Personal.Set("");
            var bytes=Encoding.UTF8.GetString(File.ReadAllBytes(file));
            Require(!bytes.Contains("here") && !bytes.Contains(ticket!),"encrypted");
            var reload=new Feedback(file);
            reload.Enable(true);
            Require(reload.Decision("here")==2,"restart");
            reload.Record(ticket,false);
            Require(phrase.Suggest("here",2,true,reload)=="here","veto");
            Require(reload.Decision("hereafter")==-1,"protected prefix");
            reload.Record(reload.Ticket("hello"),true);
            Require(reload.Forget("HERE") && !reload.Forget("here"),"forget one");
            var verify=new Feedback(file);
            verify.Enable(true);
            Require(verify.Decision("here")==0 && verify.Decision("hello")==1,"forget persisted");
            Personal.Reject(StringComparer.OrdinalIgnoreCase.GetHashCode("yt"));
            Require(Personal.Protected("yt") && Personal.Forget("YT") && !Personal.Protected("yt"),"undo short");
            reload.Enable(false);
            Require(reload.Decision("here")==0 && File.Exists(file),"off");
            Personal.Set("ghbdtn");
            reload.Clear();
            Require(!File.Exists(file) && Personal.Protected("ghbdtn"),"separate reset");
            File.WriteAllText(file,"broken");
            var bad=new Feedback(file);
            bad.Enable(true);
            Require(!bad.Enabled && bad.Error!=null && File.ReadAllText(file)=="broken","corrupted file");
            File.WriteAllText(file,"{}");
            var legacy=Preferences.Read(file);
            Require(!legacy.Learning && legacy.Contextual,"legacy settings");
            (legacy with {Learning=true,Contextual=false}).Save(file);
            var saved=Preferences.Read(file);
            Require(saved.Learning && !saved.Contextual,"persist settings");
            return count;
        }
        finally
        {
            Preferences.Current=previous;
            Personal.Set("");
            store.Clear();
        }
    }
}

