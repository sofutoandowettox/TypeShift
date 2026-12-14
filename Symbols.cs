static class Symbols
{
    // Outside Hybrid's -3..3 range. The immediately preceding letter is Cyrillic.
    internal const int AttachedToRussian=4;
    internal static volatile bool Enabled=true;
    internal static volatile bool ShiftFive=true;
    internal static bool IsMark(char c) => "&%$^#@/?!№\"".Contains(c);

    internal static string Finish(string word,string ending,int context)
    {
        if(!Enabled || ending.Length==0 || !word.All(char.IsLetter)) return word+ending;
        bool ru=word.All(c=>c>='Ё');
        if(ru || context>=2 && word.Length>2) ending=ending.Replace('&','?');
        if(ru && ShiftFive) ending=ending.Replace('%','?');
        return word+ending;
    }

    internal static string Correct(string token,int context,bool complete)
    {
        if(token.Length==0 || InputGuard.Token(token)) return token;
        if(!IsMark(token[^1]))
            return Live.Suggest(token,context,complete);
        if(token.Length>=2 && "?!&%".Contains(token[^1]) && "?!&%".Contains(token[^2]))
        {
            var stem=token.TrimEnd('?','!','&','%');
            if(Personal.Protected(token)) return token;
            if(stem.Length==0)
                return context==AttachedToRussian ? Finish("",token,context) : token;
            if(!stem.All(char.IsLetter)) return token;
            return Finish(Live.Suggest(stem,context,true),token[stem.Length..],context);
        }
        var body=token[..^1];
        char mark=token[^1];
        if(body.Any(c=>!Layout.IsKey(c))) return token;
        var word=Live.Suggest(body,context,true);
        if(!Enabled || Personal.Protected(token)) return word+mark;
        bool russian=word.Length==0 ? context>0 :
            word.All(c=>c is >= 'А' and <= 'я' or 'ё' or 'Ё') ||
            context>=2 && word.Length>2 && word.All(char.IsLetter) && mark=='&';
        if(!russian) return word+mark;
        char result=mark switch
        {
            '&'=>'?',
            '%' when ShiftFive && (word.Length>0 || context==AttachedToRussian)=>'?',
            '^' when word.Length>0 || context==AttachedToRussian=>':',
            '$' when word.Length>0 || context==AttachedToRussian=>';',
            '/' when word.Length>0 || context==AttachedToRussian=>'.',
            '#' when word.Length==0 && context!=AttachedToRussian=>'№',
            '@' when word.Length==0 && context!=AttachedToRussian=>'"',
            _=>mark
        };
        return word+result;
    }
}

