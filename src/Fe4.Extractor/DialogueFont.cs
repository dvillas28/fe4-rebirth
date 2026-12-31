namespace Fe4.Extractor;

/// <summary>Unicode readings of the glyphs of the Japanese 2bpp font at $928000, $938000 and $948000.</summary>
internal static class DialogueFont
{
    private const char Unknown = '■';

    // Six pages starting at code $10. The unknown ones are blank, repeated in bold, or four kanji that no text uses and that
    // cannot be told apart from others by their picture.
    private static readonly string[] Pages =
    [
        "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをんがぎ" +
        "ぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽぁぃぅぇぉっゃゅょアイウエオカキクケコサシスセソタ" +
        "チツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワンガギグゲゴザジズゼゾダヂヅデドバビブベ" +
        "ボヴパピプペポァィゥェォッャュョー０１２３４５６７８９､｡！？･｢｣（）～　ＡＢＣＤＥＦＧＨＩＪ" +
        "ＫＬＭＮＯＰＱＲＳＴＵＶＷＸＹＺ．一二三四五六七八九十■■■■■■■■■■■■■■■■■■■■■",
        "■■■■■■■■■♥ヲ■■■■■神何会賊大男元気出状今皇帝聖寺恩勇者苦加争攻撃力守備魔竜石団闘技" +
        "場店必殺道書杖系星話兵士使用運速法軍白火飛地暗黒進城海人騎院王子女様父行戦来母山集剣国待祖老東方" +
        "辺境小援助両親討身愛姉姫才々沈年日対岸街彼解放島南北西近村旅悪知陸草原建以他土占領狼名弟半公数月" +
        "前主破同盟内財宝敵箱俺奴中央路下都谷築無砦最将指揮唯門始後退入休養税金自治好意的傭久喜持願質捕要" +
        "塞決罠言見性恐思上悲辛分代救率末千宮物多達目市家統合事世黙種武器挑血筋貴陰独立偉手痛敗向豊水緑美",
        "荒迎全部隊取罪賢光殿阻止英雄強背隣未開族切従現弱復活受猛誇滅亡古高度絶動塔司祭失追込包囲所突散残" +
        "選命巣歩盗港心着生足移文明望時平和支配激界秘野乱域帯難関打倒死槍弓斧民位先利兄氷信真正義忠誠臣婚" +
        "礼廷伯伝説炎紋章景反爵枢卿侯断記録初写消第町隷天空駆遠征連去嘆紅峡墓謎再奪回落帰還壇制圧病終編相" +
        "商勝負続表示賞怖然異壊護熱識各装妹安貨侵玉座準鉄銀屋百封印盾電間橋併脱防壮冷昔途官黄狂志希重栄発" +
        "歴語味体令精鋭邪協接完政緒節砂漠灼太陽当党本能少作幸理新夫逃略不永参惨減成共訪誘感与挟長具担急由",
        "耳産拐視超仲変務償売買声教恋員服修屈注巨情馬徒森得機軽経験昇格扱有若涙効特殊離存在呪仕御興蛮化外" +
        "抵抗処刑掃陛獄可個室形択引控旗密林掘設赤短乗卑劣友逆派遣拠踊迷宿勉学伐福限議営被果保害期埋溶岩別" +
        "想像雲眼凍肌転陣崩衛息類脈実憶非術郊鋼継承談遺増磨活孤児風結尽諸浪複否定留戻請流側任僧侶称号念忘" +
        "涯妻災頼姿甲申遊委貯良弔漁師捨雑託娘告赴予裂努焼役仮面暮我堂腕輩導業創史績敬応計了暖規模報皆払混" +
        "双口降伏改革幅侮悔毎牢■肉到却妃倍迫求職魂紙標通供許局送絡孫扉約束万左右峠闇稼嫁走台握宣覇唱怒■",
        "付頃盛衰徴低牙没鈍細拓■川募陥呼起誕権泣欲河音返段階功況頭歯車式■寸探織筈酷私囚君造訳組授誓早郎" +
        "固我手品挙総危猟雇寄顔捜等裏為働預謀犬吠容態置腹次勢深刻図朝葉延覚悟怪巻丈影腰抜序舞誰獅刃霊巫首" +
        "片貸聞険住柄昼楽係借甥荷閉善積晴証益困逝確責満惜渉交泥条憎答調価値犠牲誉裔直抱居招労押簡案傷砕至" +
        "隠認易幼端育線己哀契優雅毒差厚更叩画障便罰広顧属暦虐宰狩油舌吟詩掟拡里拍駐維問題過番粛汚胎謝幕奇" +
        "跡赦蜂額展恥孝肩雷禁管臨投周単矢儀弾床拒貿富歓群凱旋鳥春雪典毛根旧余温姪基練微笑湖妙試躍快婦冗木",
        "芸糸衣惑庶咲花清尊因夜甘弁汗誤件校例",
    ];

    /// <summary>Each known letter once, with the place of the first of its glyphs.</summary>
    public static IEnumerable<(char Letter, int Page, int Code)> Letters =>
        Pages.SelectMany((letters, page) => letters.Select((letter, index) => (Letter: letter, Page: page, Code: index + 0x10)))
            .Where(glyph => glyph.Letter != Unknown)
            .DistinctBy(glyph => glyph.Letter);

    public static char? Japanese(int page, int code)
    {
        var index = code - 0x10;
        var letters = Pages[page];
        return index < letters.Length && letters[index] != Unknown ? letters[index] : null;
    }
}
