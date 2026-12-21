static class LeadingWord
{
    internal static bool IsSubject(string word)=>word is "z" or "Z" or "ns" or "Ns" or "vs" or "Vs" or "ds" or "Ds" or "jy" or "Jy";

    internal static bool Boundary(ReadOnlySpan<char> before)
    {
        before=before.TrimEnd(' ');
        return before.IsEmpty || before[^1] is '\n' or '\r' or '.' or '!' or '?' or '…';
    }

    // Include a stranded pronoun only when it is immediately before the word.
    internal static int Offset(ReadOnlySpan<char> before)
    {
        int i=before.Length;
        while(i>0 && before[i-1]==' ') i--;
        if(i==before.Length || i==0) return 0;
        int start=i-(before[i-1] is 'z' or 'Z'?1:2);
        return start>=0 && Boundary(before[..start]) && IsSubject(before[start..i].ToString()) ? before.Length-start : 0;
    }

    internal static bool ShouldFix(string letter,string original,ref string result,bool complete)
    {
        if(!Preferences.Current.Contextual || !IsSubject(letter) || Personal.Protected(letter)) return false;
        if(letter.Length==1 && complete && original=="yt" && result==original && !Personal.Protected(original))
        {
            result="не";
            return true;
        }
        string word=result.TrimEnd('!', '?', '.', ',', ':', ';', '…');
        if(word.Length<2 || !word.All(c=>c is >= 'а' and <= 'я' or 'ё')) return false;
        if(word.Length>=3 && !original.StartsWith(word,StringComparison.Ordinal)) return true;
        if(letter.Length==2)
        {
            if(word is "уже" or "сейчас" or "тоже" or "сегодня" or "просто" or "дома" or "не") return true;
            if(!Layout.Has(word)) return false;
            string[] endings=char.ToLowerInvariant(letter[0]) switch {
                'n'=>["ешь","ишь","ёшь","ешься","ишься"],
                'v'=>["ем","им","ём","емся","имся"],
                'd'=>["ете","ите","ёте","етесь","итесь"],
                _=>["ет","ит","ёт","ется","ится"]
            };
            return word.Length>=4 && endings.Any(e=>word.EndsWith(e,StringComparison.Ordinal));
        }
        return word is "не" or "бы" or "же" or "за" or "из" or "на" or "по" or "до" or "то" or
            "хочу" or "могу" or "буду" or "был" or "была" or "думаю" or "пишу" or "знаю" or "вижу" or
            "уже" or "сейчас" or "тоже" or "просто" or "люблю" or "сегодня" or "тебя" or "тебе" or "дома";
    }
}
