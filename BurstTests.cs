static class BurstTests
{
    internal static int Run()
    {
        int checks=0;
        static Burst Track(string input)
        {
            Burst b=default;
            foreach(char c in input) b=b.Add(c==' ',Symbols.IsMark(c));
            return b;
        }
        void Equal(string? actual,string? expected)
        {
            if(actual!=expected) throw new Exception($"burst: {actual} expected {expected}");
            checks++;
        }
        foreach(string target in new[] {"привет","hello","мир","world","дела","как","windows","Windows"})
        {
            string wrong=Layout.Flip(target);
            for(int mask=0;mask<(1<<target.Length);mask++)
            {
                string mixed=new(target.Select((c,i)=>(mask&(1<<i))==0?c:wrong[i]).ToArray());
                Equal(Burst.Correct(mixed).Text,target);
            }
        }
        foreach(var (input,expected) in new Dictionary<string,string> {
            ["ghbdtn "]="привет ", ["ghbdtn rfr ltkf "]="привет как дела ",
            ["руддщ цщкдв "]="hello world ", ["привtт  rаr "]="привет  как ",
            ["ghbdtn rf"]="привет rf", ["hello мир "]="hello мир ",
            ["привtn vbh "]="привет мир ", ["руддщ  "]="hello  "
        })
        {
            var b=Track(input);
            Equal(b.Match("unchanged "+input),input);
            Equal(Burst.Correct(input).Text,expected);
        }
        Equal(Track("ghbdtn ").Match("ghbdtn"),null);
        Equal(Track("ghbd").Match("abcghbd"),null);
        Equal(Track("ghbdtn ").Match("ghbdtn x"),null);
        Equal(Track("ghbdtn").Match("ghb dт"),null);
        Equal(Track("ghbdtn").Match("a@b.ru"),null);
        Equal(Track("ghbdtn").Match("ghbdtn"),"ghbdtn");
        Equal(Burst.Correct("привет я использую операционную систему цшт").Text,"привет я использую операционную систему win");
        Equal(Burst.Correct("привет я использую операционную систему цштвщцы").Text,"привет я использую операционную систему windows");
        Equal(Burst.Correct("nnndows").Text,"nnndows");
        Equal(Burst.Correct("ghbdte ").Text,"привет ");
        Equal(Burst.Correct("Ghbdte?!").Text,"Привет?!");
        Equal(Burst.Correct("ghbdnt ").Text,"привет ");
        Equal(Burst.Correct("руддш ").Text,"hello ");
        Equal(Burst.Correct("ghbdte").Text,Live.Suggest("ghbdte"));
        Equal(Burst.Correct("привеу ").Text,"привеу ");
        var prefix=ConvertedPrefix.Of("прив");
        Equal(Burst.WithContext("привеу ",0,default,prefix).Text,"привет ");
        Equal(Burst.WithContext("привte ",0,default,prefix).Text,"привет ");
        Equal(Burst.WithContext("привеу ",0,default,ConvertedPrefix.Of("друг")).Text,"привеу ");
        Equal(Burst.WithContext("ghbdte ",0,default,allowTypos:false).Text,"привеу ");
        var before=Preferences.Current;
        Preferences.Current=before with {Typos=false};
        Equal(Burst.Correct("ghbdte ").Text,"привеу ");
        Preferences.Current=before;
        Personal.Set("ghbdte");
        Equal(Burst.Correct("ghbdte ").Text,"ghbdte ");
        Personal.Set("");
        foreach(var word in new[]{"Docker","GitHub","HTTP","TypeScript","OpenAI","ChatGPT","user@example.org","snake_case","https://example.com","Node.js","Windows","Linux","Kubernetes","Spotify","программирование","микросервисы","нейросети"})
            Equal(Live.Suggest(word),word);
        Equal(Live.Suggest("цштвщцы",3),"windows");
        Equal(Live.Suggest("ghbdtn",-3),"привет");
        Equal(Live.Suggest(Layout.Flip("микросервисы")),"микросервисы");
        Equal(Live.Suggest(Layout.Flip("virtualization")),"virtualization");
        if(Hybrid.Context("привет как дела")!=3 || Hybrid.Context("how are you")!=-3)
            throw new Exception("context");
        Equal(Live.Suggest("микро"+Layout.Flip("сервисы")),"микросервисы");
        foreach(var (source,result) in new Dictionary<string,string> {
            ["как дела&"]="как дела?", ["как дела%"]="как дела?", ["ghbdtn&"]="привет?",
            ["Как дела& "]="Как дела? ", ["как установить Windows&"]="как установить Windows?",
            ["готово/"]="готово.", ["важно^"]="важно:", ["да$"]="да;", ["заказ #"]="заказ №",
            ["он сказал @"]="он сказал \"", ["50%"]="50%", ["R&D"]="R&D", ["AT&T"]="AT&T",
            ["hello&"]="hello&", ["test@example.org"]="test@example.org", ["https://a.com/?x=1&b=2"]="https://a.com/?x=1&b=2",
            ["цштвщцы?"]="windows?", ["Как дела?"]="Как дела?", ["и 20%"]="и 20%"
        }) Equal(Burst.Correct(source).Text,result);
        Equal(Track("&").Match("привет&"),"&");
        Equal(Track("&").Match("приветт"),null);
        Symbols.Enabled=false;
        Equal(Burst.Correct("как дела&!").Text,"как дела&!");
        Equal(Burst.Correct("как дела&").Text,"как дела&");
        Symbols.Enabled=true;
        Symbols.ShiftFive=false;
        Equal(Burst.Correct("как дела%!!").Text,"как дела%!!");
        Equal(Burst.Correct("как дела%").Text,"как дела%");
        Symbols.ShiftFive=true;
        Personal.Set("ghbdtn");
        Equal(Burst.Correct("ghbdtn?!").Text,"ghbdtn?!");
        Equal(Live.Suggest("ghbd"),"ghbd");
        Equal(Live.Suggest("ghbdtn"),"ghbdtn");
        Personal.Set("");
        Personal.Reject(StringComparer.OrdinalIgnoreCase.GetHashCode("рудд"));
        Equal(Live.Suggest("руддщ"),"руддщ");
        Equal(FirefoxBar.Query("ghbdtn",6,6,Track("ghbdtn"),out _),"ghbdtn");
        Equal(FirefoxBar.Query("ghbdtn.example",6,14,Track("ghbdtn"),out bool whole),"ghbdtn");
        if(!whole) throw new Exception("completion");
        Equal(FirefoxBar.Query("ghbdtn.example",6,10,Track("ghbdtn"),out _),null);
        Equal(FirefoxBar.Query("ghbdtn.example",0,14,Track("ghbdtn"),out _),null);
        Equal(FirefoxBar.Query("ghbdtn.example",6,14,Track("ghbd"),out _),null);
        foreach(var url in new[]{"https://site.test/ghbdtn","site.test","about:config","user@ghbdtn","file:///ghbdtn","site/?q=ghbdtn"})
            Equal(FirefoxBar.Query(url,url.Length,url.Length,Track("ghbdtn"),out _),null);
        foreach(var (source,expected) in new[]{
            ("что, ","что, "), ("стол, ","стол, "), ("пhиdеn, ","привет, "), ("hello, ","hello, "), ("привет, ","привет, "),
            ("ghbdtn, ","привет, "), ("ghbdtn. ","привет. "), ("git checkout ghbdtn ","git checkout ghbdtn ")})
        {
            string seen="";
            foreach(char c in source) seen=Burst.Correct(seen+c).Text;
            Equal(seen,expected);
        }
        return checks;
    }
}
