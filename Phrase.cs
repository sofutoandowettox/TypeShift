// A compact set of collocations for ambiguous key sequences. Only the three
// adjacent words are kept, and only while evaluating the current text.
readonly record struct Phrase(string? Older,string? Last,bool MidSentence=false,string? Third=null,bool OpenQuote=false)
{
    static readonly Dictionary<string,HashSet<string>> cues=new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,List<string>> variants=new();
    static Phrase()
    {
        void Add(string word,string groups) =>
            cues[word]=new(groups.Split('|'),StringComparer.OrdinalIgnoreCase);
        Add("руку","возьми меня за|положи на мою|дай мне|дай|за|подними|поднял|подняла|протяни|протянул|опусти|правую|левую|держи|пожми|пожал|свою|твою|мою|мне свою");
        Add("руки","вымой|помой|мойте|мои|твои|свои|обе|подними|поднял|подняла|опусти|чистые|золотые|дрожат|грязные|протяни");
        Add("рук","для|нет|из|двух|пара|мытья|своих|твоих|моих|сухих|чужих");
        Add("луны","свет|свете|фаза|фазы|поверхность|поверхности|сияние|полной|восход|затмение|до|орбита");
        Add("муки","немного|ложку|стакан|граммов|пшеничной|добавь|килограмм|пачку");
        Add("еще","мне нужно|давай|нужно|будет|есть|я хочу|повтори|хочешь|скажи|можно");
        Add("тут","я уже|мы уже|я|мы|кто|что|останься|стой|буду|он|она");
        Add("here","please join us|you can park|come|right|click|am|is|was|be|over|around|from|stay|sit|start|stop|up|down|out|live|work|back|already|get|look|arrived|wait|are");
        Add("her","love|saw|met|tell|call|told|give|with|for|ask|know|see|help|find|miss|like|speak to|talk to|visit|from|about|kiss|thank|without");
        Add("keys","my|your|his|her|the|car|house|both|press|arrow|two|these|those|lost|private|public|api|shortcut|keyboard");
        Add("verb","regular|irregular|a|the|modal|auxiliary|transitive|main|english|action");
        Add("herb","fresh|dried|an|medicinal|culinary|green|fragrant");
        Add("что","потому|только|кое|ну|за|про|на|так|вот|это");
        Add("про","расскажи|рассказать|слышал|слышала|читал|читала|фильм|книга|книгу");
        // Index only short ambiguous pairs. A layout switch can occur at any letter.
        foreach(var target in cues.Keys)
        {
            var other=Layout.Flip(target);
            if(target.Length>6 || !other.All(char.IsLetter)) continue;
            for(int mask=0;mask<(1<<target.Length);mask++)
            {
                string spelling=new(target.Select((c,i)=>(mask&(1<<i))==0 ? c : other[i]).ToArray());
                if(!variants.TryGetValue(spelling,out var options)) variants[spelling]=options=new();
                options.Add(target);
            }
        }
    }

    internal static Phrase From(string prior)
    {
        prior=prior[(Math.Max(prior.LastIndexOf('\n'),prior.LastIndexOf('\r'))+1)..];
        Phrase result=default;
        foreach(var w in prior.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).TakeLast(3))
            result=result.Next(w);
        return result with {MidSentence=!LeadingWord.Boundary(prior),OpenQuote=prior.Count(c=>c=='"')%2!=0};
    }
    internal Phrase Next(string word)
    {
        if(word.Length==0) return this;
        bool quoted=OpenQuote ^ (word.Count(c=>c=='"')%2!=0);
        return word.All(char.IsLetter) ? new(Last,word,Third:Older,OpenQuote:quoted) : new(null,null,OpenQuote:quoted);
    }
    bool Matches(string word) => !string.IsNullOrEmpty(Last) && cues.TryGetValue(word,out var set) &&
        (set.Contains(Last) || (!string.IsNullOrEmpty(Older) && set.Contains(Older+" "+Last)) ||
        (!string.IsNullOrEmpty(Third) && set.Contains(Third+" "+Older+" "+Last)));

    internal string Suggest(string token,int context,bool complete,Feedback? memory=null,ConvertedPrefix prefix=default,bool allowTypos=true)
    {
        if(Preferences.Current.Contextual && complete && token is ("yt" or ";t" or ",s") &&
            Last?.ToLowerInvariant() is ("я" or "ты" or "мы" or "вы" or "он" or "она" or "они") &&
            !Personal.Protected(token)) return Layout.Flip(token);
        if(Symbols.Enabled && OpenQuote && !token.Contains('"') && token.Contains('Э') &&
            !InputGuard.Token(token) && !Personal.Protected(token))
        {
            var end=token.TrimEnd('!', '?', ',', '.', ';', ':').Length;
            if(end>2 && token[end-1]=='Э' && char.IsLower(token[end-2]) && Layout.Has(token[..(end-1)]))
                return token[..(end-1)]+'"'+token[end..];
        }
        if(Symbols.Enabled && token.Length>=4 && token[0]=='Э' && token[^1]=='Э' &&
            token[1..^1].All(char.IsLower) && Layout.Has(token[1..^1]) && !Personal.Protected(token))
            return "\""+token[1..^1]+"\"";
        if(token.Contains('"'))
        {
            if(InputGuard.Token(token) || Personal.Protected(token)) return token;
            int first=token.StartsWith('"')?1:0;
            int end=token.TrimEnd('!', '?', ',', '.', ';', ':').Length;
            bool closed=end>first && (token[end-1]=='"' ||
                Symbols.Enabled && first==1 && end>2 && token[end-1]=='Э' && char.IsLower(token[end-2]));
            if(closed) end--;
            if(end<=first || token.AsSpan(first,end-first).Contains('"')) return token;
            string inner=Suggest(token[first..end],context,complete || closed,memory,prefix,allowTypos);
            return token[..first]+inner+(closed?"\""+token[(end+1)..]:token[end..]);
        }
        bool typo=allowTypos && Preferences.Current.Typos && token.Length>=5 &&
            (complete || "!?.,:;&%".Contains(token[^1]));
        if(token.Length<3 || (!typo && !Feedback.Local.Enabled && memory==null && (!Preferences.Current.Contextual || string.IsNullOrEmpty(Last))))
            return Symbols.Correct(token,context,complete);
        if(InputGuard.Token(token) || Personal.Protected(token)) return token;
        int n=token.TrimEnd('!', '?', ',', '.', ';', ':','&','%').Length;
        var word=token[..n];
        if(n>=3 && word.All(char.IsLetter) && !Personal.Protected(word))
        {
            int preference=(memory??Feedback.Local).Decision(word);
            if(preference<0) return token;
            bool boundary=complete || n<token.Length;
            if(boundary && preference==2) return Symbols.Finish(Layout.Flip(word),token[n..],context);
            if(Preferences.Current.Contextual && !string.IsNullOrEmpty(Last) && variants.TryGetValue(word,out var options))
            {
                foreach(var target in options)
                    if(Matches(target)) return boundary ? Symbols.Finish(target,token[n..],context) : token;
            }
            if(typo && boundary && n is >=5 and <=14 && !Layout.Has(word))
            {
                var exact=Symbols.Correct(token,context,complete);
                if(Layout.Has(exact) || Layout.Has(exact.TrimEnd('!', '?', ',', '.', ';', ':','&','%'))) return exact;
                var fixedWord=Typo.Correct(word,prefix,!exact.StartsWith(word,StringComparison.Ordinal));
                return fixedWord==null ? exact : Symbols.Finish(fixedWord,token[n..],context);
            }
        }
        return Symbols.Correct(token,context,complete);
    }
}

