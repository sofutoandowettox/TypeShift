static class LeadingWord
{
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
        if(i==before.Length || i==0 || before[i-1] is not ('z' or 'Z')) return 0;
        return Boundary(before[..(i-1)]) ? before.Length-i+1 : 0;
    }

    internal static bool ShouldFix(string letter,string original,ref string result,bool complete)
    {
        if(!Preferences.Current.Contextual || letter is not ("z" or "Z") || Personal.Protected(letter)) return false;
        if(complete && original=="yt" && result==original && !Personal.Protected(original))
        {
            result="не";
            return true;
        }
        string word=result.TrimEnd('!', '?', '.', ',', ':', ';', '…');
        if(word.Length<2 || !word.All(c=>c is >= 'а' and <= 'я' or 'ё')) return false;
        if(word.Length>=3 && !original.StartsWith(word,StringComparison.Ordinal)) return true;
        return word is "не" or "бы" or "же" or "за" or "из" or "на" or "по" or "до" or "то" or
            "хочу" or "могу" or "буду" or "был" or "была" or "думаю" or "пишу" or "знаю" or "вижу" or
            "уже" or "сейчас" or "тоже" or "просто" or "люблю" or "сегодня" or "тебя" or "тебе" or "дома";
    }
}
