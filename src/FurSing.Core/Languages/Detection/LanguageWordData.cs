namespace FurSing.Core.Languages;

/// <summary>Datos incrustados del detector: palabras frecuentes de cada idioma latino, interjecciones y marcas.</summary>
internal static class LanguageWordData
{
    /// <summary>Idiomas de escritura latina, en el orden del vector de puntuaciones.</summary>
    public static readonly string[] LatinCodes = { "es", "en", "pt", "fr", "it", "de" };

    /// <summary>Listas de palabras en el mismo orden que <see cref="LatinCodes"/>.</summary>
    public static readonly string[] Words =
    {
        // es
        "de la que el en y a los se del las un por con no una su para es al lo como más pero sus le ya o fue este ha sí porque esta son entre cuando muy sin sobre también me hasta hay donde quien desde todo nos durante todos uno les ni contra otros ese eso ante ellos e esto mí antes algunos qué unos yo otro otras otra él tanto esa estos mucho quienes nada muchos cual poco ella estar estas algunas algo nosotros mi mis tú te ti tu tus ellas os eres soy estoy está estás tengo tienes quiero puedo voy vas vamos dime siempre nunca hoy mañana ayer noche día corazón amor vida mundo cómo dónde cuándo quién aquí allí ahora después todavía aún solo sola contigo conmigo ojalá dices dijo dije vez todas cada nuestro nuestra mío mía puedes quieres sé sabes estaba era fueron ser tener hacer ir ver dar decir sentir vivir tan siento tiempo ven vente quédate quedate cielo luz sol luna mar cuerpo sueño sueños lejos cerca mejor peor bajo dentro fuera nadie alguien mientras aunque sino pues entonces vuelve vuelvo volver mirada mirar beso besos",
        // en
        "the of and to in is you that it he was for on are as with his they i at be this have from or one had by but not what all were we when your can said there use an each which she do how their if will up other about out many then them these so some her would make like him into time has look two more write go see no way could people my than first been call who its now find long down day did get come made may part love heart baby night dream feel know me am being just never always want need gonna wanna tell say let us our tonight tomorrow today forever without world fire eyes stay away still every where here too only why please cry dance sing song hold again back give take little right wish believe those think very much over under through before after because while between should does doesn't ever even both really sky light girl boy dark run fly fall cold hot burn rain sun moon sea blue red comes going goes gone leave left told lost found hear heard best better own such off ours mine yours hers it's",
        // pt
        "de a o que e do da em um para é com não uma os no se na por mais as dos como mas foi ao ele das tem à seu sua ou ser quando muito há nos já está eu também só pelo pela até isso ela entre era depois sem mesmo aos ter seus quem nas me esse eles estão você tinha foram essa num nem suas meu às minha têm numa pelos elas havia seja qual será nós tenho lhe deles essas esses pelas este fosse dele tu te vocês vos lhes meus minhas teu tua teus tuas nosso nossa nossos nossas dela delas esta estes estas aquele aquela isto aquilo estou estamos estava coração amor vida mundo onde nunca sempre hoje amanhã noite saudade beijo obrigado tudo nada aqui agora ainda sozinha contigo comigo tomara vou vai vamos diz quero posso pra pro tô né ficar fazer dizer sinto sei sabe cada todos todas tão bem bom boa melhor lua mar céu sol vem fica fique volta volto olhar longe perto dentro fora ninguém alguém enquanto embora então ontem sonho sonhos corpo",
        // fr
        "de la le et les des en un du une que est pour qui dans a par plus pas au sur ne se ce il sont avec son ou mais comme on nous je vous tu elle ils elles mon ma mes ton ta tes sa ses notre votre leur leurs cet cette ces moi toi lui eux me te y dont où quand si très tout tous toute toutes rien aussi bien encore jamais toujours déjà maintenant demain hier jour nuit coeur cœur amour vie monde sans sous entre chez être avoir fait faire suis es êtes sommes ai as avons avez ont j' l' d' qu' n' s' c' m' t' jusqu' peux veux dis vais va oui non merci pourquoi comment parce reste viens ici aime aimer aimes belle beau bonne bon pleure pleurer chanson revenir viendras lune soleil mer ciel loin près dedans dehors personne quelqu' pendant alors bientôt rêve rêves corps étoiles voix sens sais sait voir dire",
        // it
        "di e il la che in a per un è non con le si da una i come più ma lo al del della dei delle sono ha ho mi ti ci vi ne se io tu lui lei noi voi loro mio mia miei mie tuo tua suo sua nostro nostra questo questa quello quella cosa perché però anche quando dove chi cui tutto tutti niente nulla sempre mai ancora già adesso oggi domani ieri notte giorno cuore amore vita mondo senza sul sulla nel nella nei negli dal dalla dall' dell' all' l' un' c' quest' sei sto stai sta stiamo voglio vuoi vado vai andiamo dimmi vieni sì grazie ciao magari ahi resta stanotte alba fino dire fare bene tanto troppo molto bello bella amo ami ama andare andato vuole puoi può dietro sopra sotto dentro fuori mentre quasi ogni solo due tre prima dopo ora qui qua lì là grande piccolo nuovo me tutta tutte luna sole mare cielo lontano vicino nessuno qualcuno ricordo ricordi sogno sogni stelle voce occhi",
        // de
        "der die und in den von zu das mit sich des auf für ist im dem nicht ein eine als auch es an werden aus er hat dass sie nach wird bei einer um am sind noch wie einem über einen so zum war haben nur oder aber vor zur bis mehr durch man dann soll ich du wir ihr mich dich mir dir uns euch mein dein sein unser kein meine deine seine meinen deinen deiner bin bist seid will willst kann kannst muss musst ja nein heute morgen gestern nacht tag herz liebe leben welt immer nie wieder jetzt hier dort warum wo was wer wann wenn weil ohne unter zwischen allein alles nichts gehst geh komm bleib sag lass schön lieben liebst sehr gut gute guten keine niemand jemand während obwohl also doch schon wirklich zurück bleibst kommst gehen sehen sehe sieh sonne mond meer himmel fern nah traum träume stern sterne stimme augen",
    };

    /// <summary>Interjecciones y préstamos que no dicen nada del idioma; <c>la na da ha</c> no están porque son palabras reales en es, fr, it y de.</summary>
    public const string Neutral =
        "oh ah ooh uh mm mmm hmm hm woah whoa ay aye eh yeah yeh hey ey haha lala nana doo dum woo ooo aah ohh ahh ok okay baby amen hallelujah yea mhm";

    /// <summary>Contracciones inglesas que se conservan como una sola palabra.</summary>
    public const string EnglishContractions =
        "i'm don't can't you're it's i'll i've we're that's what's let's ain't gonna wanna gotta 'cause wouldn't won't didn't isn't they're he's she's there's couldn't doesn't i'd you'll we'll you've aren't wasn't";

    /// <summary>Palabras frecuentes que separan el ruso del ucraniano.</summary>
    public const string RuWords = "и в не на я что он с как это ты мне мы но она все так его да мой тебя тебе меня был была есть нет когда только уже ещё где для бы";
    public const string UkWords = "і й та що як це ти не я на у в до мені ми але вона всі так його мій тебе тобі мене був була є ні коли тільки вже ще де для би";

    /// <summary>Caracteres propios del chino que no se usan en japonés; sin ellos un texto solo de hanzi queda empatado entre chino y japonés.</summary>
    public const string ZhMarkers = "的了我你不是在有这个们吗呢吧著說這個們嗎麼什没";
}
