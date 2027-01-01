using System.Text;

// Only counts and separator positions survive between physical keystrokes.
readonly record struct Burst(int Count, ulong Spaces, ulong Marks=0,ConvertedPrefix Prefix=default)
{
    internal const int Limit=48;
    internal bool Ready => Count>=3 || Marks!=0;
    internal Burst Add(bool space,bool mark=false) => new(Math.Min(Count+1,Limit),
        ((Spaces<<1) | (space?1UL:0)) & ((1UL<<Limit)-1),
        ((Marks<<1) | (mark?1UL:0)) & ((1UL<<Limit)-1),Count<Limit?Prefix:default);

    internal string? Match(string before)
    {
        if (!Ready || before.Length<Count) return null;
        var suffix=before[^Count..];
        for(int i=0;i<Count;i++)
        {
            char c=suffix[Count-1-i];
            if (((Marks>>i)&1)!=0)
            {
                if(!Symbols.IsMark(c) && c!='Э') return null;
            }
            else if (((Spaces>>i)&1)!=0 ? c!=' ' : !Layout.IsKey(c)) return null;
        }
        // Never reconstruct the end of a word that started before this burst.
        if (before.Length>Count && !char.IsWhiteSpace(before[before.Length-Count-1]) && !Symbols.IsMark(suffix[0]))
        {
            int boundary=suffix.IndexOf(' ');
            if (boundary<0) return null;
            suffix=suffix[(boundary+1)..];
        }
        return suffix;
    }

    internal static (string Text,int Language) Correct(string text,int context=0) =>
        WithContext(text,context,default);

    internal static (string Text,int Language) WithContext(string text,int context,Phrase phrase,ConvertedPrefix prefix=default,bool allowTypos=true)
    {
        if(InputGuard.CodeLine(text)) return (text,0);
        bool inCode=false;
        bool paired=text.IndexOf('`')!=text.LastIndexOf('`');
        var parts=text.Split(' ');
        int language=0;
        bool sentenceStart=!phrase.MidSentence;
        int pronoun=-1;
        for(int i=0;i<parts.Length;i++)
        {
            var word=parts[i];
            if(word.Length==0) continue;
            bool skip=inCode;
            foreach(char c in word) if(c=='`') inCode=!inCode;
            if(skip || inCode && word.StartsWith('`') && (paired || !Layout.Has(Layout.Flip(word))))
            {
                phrase=default;
                pronoun=-1;
                sentenceStart=false;
                continue;
            }
            var candidate=phrase.Suggest(word,context,i<parts.Length-1,prefix:i==0?prefix:default,allowTypos:allowTypos);
            if(pronoun>=0 && LeadingWord.ShouldFix(parts[pronoun],word,ref candidate,i<parts.Length-1))
            {
                parts[pronoun]=Layout.Flip(parts[pronoun]);
                language=1049;
            }
            pronoun=sentenceStart && LeadingWord.IsSubject(word) ? i : -1;
            sentenceStart=LeadingWord.Boundary(candidate);
            phrase=phrase.Next(candidate);
            context=Hybrid.Advance(context,candidate);
            if(candidate==word) continue;
            parts[i]=candidate;
            if(!Symbols.IsMark(word[^1]) || candidate[..^1]!=word[..^1])
                language=candidate.TrimStart('"').FirstOrDefault()>='Ё'?1049:1033;
        }
        // Keep the user's layout at a slash boundary (paths and alternatives).
        if(text.TrimEnd(' ').EndsWith('/')) language=0;
        return (string.Join(' ',parts),language);
    }
}
