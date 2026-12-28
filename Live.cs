static class Live
{
    // Do not change a prefix that can still grow into a known source word.
    static readonly Lazy<HashSet<string>> Prefixes = new(() => {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var word in Layout.Dictionary)
            for (int n=3; n<=Math.Min(32,word.Length); n++) set.Add(word[..n]);
        return set;
    });
    static bool Known(string s) => Prefixes.Value.Contains(s) || Layout.Has(s);
    public static void WarmUp() { _=Prefixes.Value; _=Hybrid.Score("test"); }

    // A layout request can take effect between any two letters.
    static string Unmix(string s,int context,bool complete)
    {
        if (!s.Any(c=>c>='Ё') || !s.Any(c=>c<'Ё')) return s;
        string Convert(bool ru) => new(s.Select(c=>(c>='Ё')==ru ? c : Layout.Flip(c.ToString())[0]).ToArray());
        var en=Convert(false);
        var ru=Convert(true);
        if(complete)
        {
            bool exactEn=en.All(char.IsLetter) && Layout.Has(en);
            bool exactRu=ru.All(char.IsLetter) && Layout.Has(ru);
            if(exactEn!=exactRu) return exactEn ? en : ru;
            if(exactEn && exactRu)
            {
                long fEn=Layout.Frequency(en),fRu=Layout.Frequency(ru);
                if(fEn>8*fRu && context<=0) return en;
                if(fRu>8*fEn && context>=0) return ru;
                return s;
            }
        }
        bool english=en.All(char.IsLetter) && Known(en);
        bool russian=ru.All(char.IsLetter) && Known(ru);
        if(english!=russian) return english ? en : ru;
        if(s.Length<5) return s;
        var (net,tri)=Hybrid.Score(s);
        double value=.60*net+.40*tri+context*.45;
        if(value>=9 && net>3 && tri>3 && ru.All(char.IsLetter)) return ru;
        if(value<=-9 && net< -3 && tri< -3 && en.All(char.IsLetter)) return en;
        return s;
    }

    public static string Suggest(string s,int context=0,bool complete=false)
    {
        if (s.Length is < 3 or > 32 || Personal.Protected(s) ||
            s.Skip(1).Any(char.IsUpper) && s.Any(char.IsLower)) return s;
        bool mixed=s.Any(c=>c>='Ё') && s.Any(c=>c<'Ё');
        if(s.Length==3 && s[^1] is (',' or '.') && s[..2].All(c=>c is >= 'а' and <= 'я' or 'ё') && Layout.Has(s[..2])) return s;
        if(s.Length>=4 && s.All(Layout.IsKey) && s[^1] is ',' or '.' or ';' or ':')
        {
            // A comma can be б and a period can be ю. Prefer the whole
            // dictionary word before considering a punctuation suffix.
            var stem=s[..^1];
            if(stem.All(char.IsLetter) && Layout.Has(stem) &&
                (stem.All(c=>c>='Ё') || stem.All(c=>c<'Ё'))) return s;
            if(!complete && !mixed && Known(s)) return s;
            var full=mixed ? Unmix(s,context,true) : Layout.Flip(s);
            if(full.All(char.IsLetter) && Layout.Has(full)) return full;
            if(mixed && stem[^1] is ',' or '.' or ';')
            {
                var physical=Unmix(stem,context,true);
                if(Layout.Has(physical)) return physical+s[^1];
            }
            var candidate=Suggest(stem,context,true);
            if(Layout.Has(candidate)) return candidate+s[^1];
        }
        if(mixed && complete && s.All(Layout.IsKey))
        {
            var fixedWord=Unmix(s,context,true);
            return Layout.Has(s) && !Layout.Has(fixedWord) ? s : fixedWord;
        }
        if(Layout.Has(s))
        {
            if(complete && Math.Abs(context)>=2 && s.All(char.IsLower))
            {
                var alternative=Layout.Flip(s);
                if(alternative.All(char.IsLetter) && (alternative[0]>='Ё')==(context>0) &&
                    Layout.Frequency(alternative)>50L*Math.Max(1,Layout.Frequency(s))) return alternative;
            }
            return s;
        }
        if(!s.All(Layout.IsKey)) return complete ? Layout.Fix(s) : s;
        if(!complete && Known(s)) return s;
        if(mixed) return Unmix(s,context,false);
        var other=Layout.Flip(s);
        if(!other.All(char.IsLetter)) return complete ? Layout.Fix(s) : s;
        int direction=other[0]>='Ё'?1:-1;
        if(other.Any(c=>(c>='Ё')!=(direction==1))) return s;
        if(Known(s))
        {
            // Wait for a boundary before changing a plausible source prefix.
            if(!complete || !Layout.Has(other)) return s;
            if(context*direction<0 && Layout.Frequency(other)<1000) return s;
        }
        if(Layout.Has(other)) return other;
        if(s.Length<4) return s;
        var (net,tri)=Hybrid.Score(s);
        double evidence=(.60*net+.40*tri+context*.45)*direction;
        if(Known(other)) return evidence>=1.5 ? other : s;
        // Out-of-vocabulary words require agreement from both models.
        if(s.Length<5 || net*direction<3 || tri*direction<3 ||
            s.All(char.IsUpper) || !s.All(char.IsLetter)) return s;
        return evidence >= (complete?7:9) ? other : s;
    }
}
