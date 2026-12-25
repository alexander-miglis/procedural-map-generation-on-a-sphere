using static PlanetGen.Core.Society.Doing;
using static PlanetGen.Core.Society.If;
using static PlanetGen.Core.Society.Where;

namespace PlanetGen.Core.Society;

/// <summary>What has to be so for somebody to do a thing. The first twenty are the tempers, bit for bit as <see cref="Temper"/> has them.</summary>
[Flags]
internal enum If : long
{
    Any = 0,
    Cheerful = 1L << 0, Gloomy = 1L << 1, Sociable = 1L << 2, Shy = 1L << 3, Pious = 1L << 4, Worldly = 1L << 5, Hardworking = 1L << 6, Lazy = 1L << 7,
    Thirsty = 1L << 8, Early = 1L << 9, Late = 1L << 10, Generous = 1L << 11, Greedy = 1L << 12, Brave = 1L << 13, Timid = 1L << 14,
    Curious = 1L << 15, Gossip = 1L << 16, HotTempered = 1L << 17, Gentle = 1L << 18, Restless = 1L << 19,

    Woman = 1L << 20, Man = 1L << 21, Young = 1L << 22, Grey = 1L << 23,
    /// <summary>Man and wife under one roof, or not.</summary>
    Wed = 1L << 24, Unwed = 1L << 25,
    /// <summary>Has children to look after in the house, and one that cannot walk far yet.</summary>
    Kids = 1L << 26, Baby = 1L << 27,
    Rich = 1L << 28, Poor = 1L << 29, Alone = 1L << 30, Lodgers = 1L << 31,
    Hens = 1L << 32, Cow = 1L << 33, Pig = 1L << 34, Garden = 1L << 35, Cat = 1L << 36,

    Monday = 1L << 37, Tuesday = 1L << 38, Wednesday = 1L << 39, Thursday = 1L << 40, Friday = 1L << 41, Saturday = 1L << 42, Sunday = 1L << 43, Workday = 1L << 44,
    Spring = 1L << 45, Summer = 1L << 46, Autumn = 1L << 47, Winter = 1L << 48,
    Parish = 1L << 49,
    /// <summary>Of children: under eight, or not.</summary>
    Little = 1L << 50, Big = 1L << 51,
    /// <summary>Somebody else under the same roof.</summary>
    Company = 1L << 52,
    /// <summary>Has nobody to do it for them.</summary>
    Humble = 1L << 53
}

/// <summary>Where a thing is done, as seen from whoever does it.</summary>
internal enum Where : byte
{
    /// <summary>Wherever they are at the time.</summary>
    Here,
    /// <summary>Under their own roof and nowhere else.</summary>
    Home,
    /// <summary>On their own doorstep if there is room in the street, and out at the back if not.</summary>
    Step,
    /// <summary>At the door of somebody a few houses on.</summary>
    Call,
    Church, Grave, Tavern, Bakery, Brewery, Baths, Granary, Almshouse, Stables, Smithy,
    /// <summary>Among people, where there is something to see.</summary>
    Square
}

/// <summary>Some short thing that somebody does. What is done on a doorstep or in the street is never done sitting on a chair.</summary>
internal readonly record struct Bit(string What, If If = Any, Doing How = Stand, Where At = Here)
{
    public Bit(string what, Doing how, Where at = Here) : this(what, Any, how, at) { }
    public Bit(string what, Where at) : this(what, Any, Stand, at) { }
    public Bit(string what, If when, Where at) : this(what, when, Stand, at) { }
}

/// <summary>Things of one sort. Nobody does one again before they have been through all the others, and those of a trade are done in their order.</summary>
internal sealed class Pack
{
    public readonly Bit[] Bits;
    /// <summary>Gone through from the first to the last and round again, going on in the morning about where they left off.</summary>
    public readonly bool InOrder;
    /// <summary>And always from the first.</summary>
    private readonly bool _fromTheTop;
    private readonly int[] _strides;
    /// <summary>
    /// Its number among all there are, from nought. That goes by which table was wanted first, so it is no good for
    /// a roll of the dice: <see cref="Mark"/> is, which comes from the words.
    /// </summary>
    public readonly int Id = Interlocked.Increment(ref _many) - 1;
    public readonly int Mark;
    private static int _many;

    private Pack(bool inOrder, bool fromTheTop, Bit[] bits)
    {
        (InOrder, _fromTheTop, Bits) = (inOrder, fromTheTop, bits);
        _strides = [.. Enumerable.Range(1, Math.Max(1, bits.Length - 1)).Where(s => Coprime(s, bits.Length))];
        foreach (Bit bit in bits)
            foreach (char letter in bit.What) Mark = unchecked((Mark ^ letter) * 16777619);
        static bool Coprime(int a, int b) { while (b != 0) (a, b) = (b, a % b); return a == 1; }
    }

    public static Pack Of(params Bit[] bits) => new(false, false, bits);
    public static Pack Steps(params Bit[] bits) => new(true, false, bits);
    public static Pack Through(params Bit[] bits) => new(true, true, bits);

    /// <summary>With which to begin on a day, and how many to go on by from one to the next.</summary>
    public (int First, int Stride) Begin(double a, double b, int day) =>
        _fromTheTop ? (0, 1) : InOrder ? ((int)((((long)(a * Bits.Length) + day * 9L) % Bits.Length + Bits.Length) % Bits.Length), 1) : ((int)(a * Bits.Length), _strides[(int)(b * _strides.Length)]);
}

/// <summary>What fills the hours of a day at home, in the order in which they come round.</summary>
internal static class Hours
{
    // ---------------------------------------------------------------- the morning

    private static readonly Pack Waking = Pack.Of(
        new("lying a moment longer", Lazy), new("lying a moment longer under the warm blanket", Winter), new("up before the bell", Early), new("being shaken awake for the second time", Late | Company),
        new("listening to the cocks crow"), new("yawning on the edge of the bed"), new("lying awake, thinking of all there is to do", Hardworking), new("trying to hold on to a dream"),
        new("rubbing the sleep out of their eyes"), new("counting the bell strokes from the bed"), new("pulling the blanket back from the other side", Wed), new("getting up quietly, so as not to wake the baby", Baby),
        new("lying still and hoping somebody else gets up first", Lazy | Company), new("groaning about their back", Grey), new("waking with a sore head", Thirsty), new("humming before their eyes are open", Cheerful),
        new("remembering that it is Sunday", Sunday), new("being climbed on by small feet", Kids));

    private static readonly Pack Dressing = Pack.Of(
        new("saying a prayer by the bed", Pious, Kneel), new("crossing themselves and pulling on a shirt"), new("looking for the other stocking"), new("mumbling an Our Father over their bootlaces"),
        new("lacing up a kirtle with cold fingers", Woman), new("tying up their hair", Woman), new("scraping yesterday's mud off their shoes", Humble), new("putting a new lace in an old shoe", Humble), new("shaking a flea out of the shirt"),
        new("putting on their Sunday best", Sunday), new("brushing the good gown", Rich | Woman), new("choosing between two hats", Rich), new("stuffing straw into a wet shoe", Poor | Humble),
        new("asking who has the comb", Wed), new("getting into clothes still damp from Monday", Tuesday | Humble), new("turning a dirty collar inside out", Friday | Humble), new("pinning a clean kerchief", Woman));

    private static readonly Pack Fire = Pack.Of(
        new("blowing up the fire", Humble), new("raking out the ashes", Humble), new("laying sticks on last night's embers", Humble), new("splitting a log for kindling", Man | Humble), new("borrowing a light from next door", Humble, Stand, Call),
        new("coughing at the smoke", Humble), new("hanging the pot over the fire", Woman), new("warming their hands at the first flames", Winter), new("setting a kettle of water to warm", Humble),
        new("scolding a fire that will not catch", HotTempered),
        new("coaxing the embers with dry moss", Gentle | Humble), new("waiting for the maid to light the fire", Rich), new("calling for hot water", Rich), new("standing with their back to a fire that somebody else lit", Rich),
        new("opening the smoke hole with a pole", Humble));

    private static readonly Pack Washing = Pack.Of(
        new("washing at the basin"), new("splashing cold water on their face"), new("combing their hair and beard", Man), new("cleaning their teeth with a hazel twig"), new("rinsing their mouth with sage water"),
        new("washing behind small ears", Kids), new("breaking the ice in the basin", Winter), new("plaiting a daughter's hair", Kids | Woman), new("looking at their tongue in a tin plate", Gloomy), new("scrubbing their hands with ash"),
        new("washing at the rain barrel", Summer, Stand, Step), new("putting a stitch in a sleeve while wearing it", Humble), new("picking straw out of their hair"));

    private static readonly Pack Tasks = Pack.Of(
        new("emptying the pot", Humble, Stand, Step), new("feeding the hens", Hens, Stand, Step), new("looking for eggs", Hens, Scrub, Step), new("milking the cow", Cow), new("letting the pig out", Pig, Stand, Step),
        new("carrying slops to the pig", Pig),
        new("shaking out the bedding", Woman | Humble, Stand, Step), new("airing the straw of the beds", Humble), new("sweeping the hearth", Humble), new("fetching bread from the bakery", Bakery), new("fetching a jug of small ale", Brewery),
        new("feeding the baby", Baby | Woman), new("changing the baby", Baby), new("dressing the little ones", Kids), new("putting out a saucer for the cat", Cat), new("setting a mousetrap", Humble), new("filling the lamp", Humble),
        new("watering the leeks", Garden | Summer), new("cutting a cabbage for the pot", Garden | Autumn), new("shovelling the step clean", Winter | Humble, Sweep, Step), new("chasing the cat off the bread", Cat),
        new("bringing in wood", Humble, Stand, Step),
        new("telling the maid what is wanted today", Rich), new("reading what came by the last carrier", Rich), new("choosing a ring", Rich), new("asking after the horses", Rich | Man),
        new("counting the silver spoons", Rich | Greedy), new("opening the shutters to see what kind of day it is"), new("waking the lodger", Lodgers), new("leaving a crust for the sparrows", Generous, Stand, Step));

    private static readonly Pack Breakfast = Pack.Of(
        new("eating bread and small ale"), new("eating porridge out of the pot", Humble), new("finishing last night's pottage", Humble), new("eating bread and dripping, standing up", Humble),
        new("eating white bread with honey", Rich), new("eating cold pie", Rich),
        new("making do with a crust and an onion", Poor), new("sharing one bowl with the children", Kids), new("dipping bread in warm milk", Cow), new("eating a boiled egg", Hens), new("eating nothing before mass", Pious | Sunday),
        new("chewing on an oatcake", Humble), new("eating the heel of a loaf with cheese", Humble), new("telling their dream over the porridge", Company), new("eating in silence", Gloomy));

    private static readonly Pack Parting = Pack.Of(
        new("seeing the children off", Kids, Wave, Step), new("looking up at the sky", Point, Step), new("bidding the neighbour good morning", Wave, Step), new("kissing the little ones", Kids), new("asking what is wanted from the market", Wednesday),
        new("asking for a clean shirt by Sunday", Man | Company | Workday), new("going over the day's work aloud", Workday), new("looking for their hat", Man), new("tying on an apron", Workday | Humble),
        new("talking to the cat", Cat), new("stopping a quarrel over a spoon", Kids),
        new("wondering aloud where the money goes", Wed), new("leaning in the doorway", Lazy, Stand, Step), new("whistling on the doorstep", Cheerful, Stand, Step), new("listening to the street wake up", Step),
        new("rolling up their sleeves", Hardworking),
        new("hearing the news over the half-door", Gossip, Talk, Step), new("standing in the first sun", Spring, Stand, Step));

    /// <summary>One of each from the bed to the door; if there is little time, only some.</summary>
    public static readonly Pack[] Rising = [Waking, Dressing, Fire, Washing, Tasks, Breakfast, Tasks, Parting];

    // ---------------------------------------------------------------- between two pieces of work

    public static readonly Pack Pauses = Pack.Of(
        new("drinking a mug of small ale", Drink), new("a word with the neighbour", Sociable, Talk), new("having the news from a pedlar", Talk), new("stretching their back"), new("chasing a dog away", Wave), new("showing a stranger the way", Point),
        new("giving a farthing to a beggar", Generous), new("sending a beggar off", Greedy, Point), new("eating an apple", Autumn, Eat),
        new("eating a pie out of their hand", Rich, Eat), new("eating a turnip raw", Poor, Eat), new("listening to a quarrel across the street", Curious), new("adding up on their fingers"), new("telling an old joke", Cheerful, Talk),
        new("grumbling about the new tax", Gloomy, Talk), new("sucking a splinter out of their thumb"), new("being asked for the money they owe", Talk), new("asking for money that is owed to them", Talk), new("watching the clouds", Lazy),
        new("saying the noon prayer early", Pious, Kneel), new("shouting at a boy on the roof", HotTempered, Point), new("sharpening their knife", Rub), new("blowing on cold hands", Winter),
        new("wiping the sweat out of their eyes", Summer), new("singing a verse to keep time", Cheerful), new("telling somebody their fortune will turn", Talk),
        new("lending a hand to lift something next door", Generous), new("being told what the alderman's wife wore", Gossip, Talk), new("sitting down for a moment", SitGround), new("scratching a flea bite"),
        new("smiling at somebody going by", Young | Unwed),
        new("looking for something they have in their other hand"), new("telling a boy to mind his manners", Talk), new("being asked how the family is", Talk), new("feeding a crust to the sparrows", Gentle, Eat),
        new("tying a rag round a cut finger"));

    /// <summary>The same for those who have a shop, and customers.</summary>
    public static readonly Pack InTheShop = Pack.Of([.. Pauses.Bits,
        new("haggling with somebody who will not buy", Talk), new("telling a customer it will be ready tomorrow", Talk), new("letting a child try the tools", Gentle), new("looking for the tool that was here a moment ago"),
        new("being asked whether it can be had cheaper", Talk), new("showing a customer the better one", Talk), new("putting a penny in the box"),
        new("listening to a customer's troubles", Talk), new("being paid in onions", Talk), new("looking over what the other shop down the street sells", Curious), new("putting a price on something and halving it", Generous),
        new("putting a price on something and doubling it", Greedy)]);

    /// <summary>Out and back in half an hour or so. One or two on a day.</summary>
    public static readonly Pack Errands = Pack.Of(
        new("borrowing a ladder", Talk, Call), new("bringing back a sieve", Woman, Talk, Call), new("fetching a mended shoe", Call), new("asking after a sick aunt", Talk, Call), new("having a letter written by the scrivener", Talk, Call),
        new("having a tooth looked at by the barber", Call), new("being shaved by the barber", Man, Stand, Call), new("paying back three pence", Call), new("taking soup to an old neighbour", Generous, Stand, Call), new("having a knife ground", Call),
        new("asking who has seen the cat", Cat, Talk, Call), new("settling whose wall it is", HotTempered, Talk, Call), new("bringing a bowl of eggs", Hens, Stand, Call), new("asking for a cutting of rosemary", Garden, Talk, Call),
        new("hearing what the midwife said", Woman | Gossip, Talk, Call), new("asking for a day's grace with the rent", Poor, Talk, Call), new("collecting a rent", Rich, Talk, Call), new("trying on a new hood", Call),
        new("inviting somebody to supper", Sociable, Talk, Call),
        new("lighting a candle for the dead", Parish, Kneel, Church), new("a word with the priest", Parish, Talk, Church), new("going to confession", Pious, Kneel, Church), new("saying a prayer to the saint of lost things", Parish, Kneel, Church),
        new("at a grave, pulling the weeds", Parish | Grey, Scrub, Grave), new("at the grave of their father", Parish, Kneel, Grave), new("laying flowers on a small grave", Parish | Spring | Woman, Kneel, Grave),
        new("queueing for a warm loaf", Bakery), new("taking their own dough to be baked", Woman, Stand, Bakery), new("choosing between two buns", Bakery), new("having a jug filled at the brewery", Brewery),
        new("tasting the new ale", Thirsty, Drink, Brewery),
        new("soaking in the hot tub", Saturday, Sit, Baths), new("washing off the week at the bathhouse", Saturday, Sit, Baths), new("having their hair washed at the bathhouse", Baths),
        new("begging the loan of a bushel of corn", Poor, Talk, Granary), new("asking the price of barley", Talk, Granary),
        new("sitting with an old friend at the almshouse", Sit, Almshouse), new("bringing broth to the almshouse", Generous, Stand, Almshouse), new("looking at a horse they cannot afford", Man, Stand, Stables),
        new("asking when the carrier leaves", Talk, Stables),
        new("fetching a mended hinge", Smithy), new("watching the smith shoe a horse", Curious, Stand, Smithy), new("a quick mug at the inn", Thirsty, Drink, Tavern), new("fetching supper beer from the inn", Tavern),
        new("reading the notice on the inn door", Curious, Stand, Tavern),
        new("watching a juggler", Square), new("listening to a singer", Square), new("watching two men wrestle", Man, Cheer, Square), new("hearing the crier out", Square), new("watching a dancing dog", Square),
        new("laughing at a man who eats fire", Cheer, Square));

    // ---------------------------------------------------------------- meals

    public static readonly Pack BeforeTable = Pack.Of(
        new("washing the dust off their hands"), new("saying grace", Pious), new("sniffing at the pot"), new("calling everybody to the table", Woman | Company), new("carving the bread"), new("laying out the bowls"),
        new("setting up the trestle table"),
        new("shooing the cat off the bench", Cat), new("wiping small hands", Kids), new("drawing a jug from the barrel"), new("asking what smells so good", Company), new("asking if it is pottage again", Gloomy | Company));

    public static readonly Pack Dinner = Pack.Of(
        new("at dinner: pottage and rye bread", Humble), new("at dinner: beans with bacon", Humble), new("at dinner: barley broth", Humble), new("at dinner: salt herring", Friday), new("at dinner: an eel pie", Friday),
        new("at dinner: pea soup, it being Friday", Friday),
        new("at dinner: roast goose", Rich | Sunday), new("at dinner: a hen in the pot", Sunday), new("at dinner: a stuffed capon", Rich), new("at dinner: onions and oat bread", Poor), new("at dinner: nettle soup", Poor | Spring),
        new("at dinner: leek pottage", Garden),
        new("at dinner: an egg in butter", Hens), new("at dinner: curds and cream", Cow | Summer), new("at dinner: blood sausage", Pig | Winter), new("at dinner: cabbage and a ham bone", Humble),
        new("at dinner: venison pasty", Rich | Autumn), new("at dinner: roast pork with apples", Rich), new("at dinner: partridges", Rich), new("at dinner: a pie with a crust like a castle", Rich),
        new("at dinner: yellow soup with saffron", Rich), new("at dinner: turnips, and no complaints", Humble),
        new("at dinner: cheese, an apple and small ale", Autumn));

    /// <summary>For those who have it out of a cloth, where they work.</summary>
    public static readonly Pack Afield = Pack.Of(
        new("eating bread and cheese", SitGround), new("eating bread and an onion", Poor, SitGround), new("eating cold bacon out of a cloth", SitGround), new("sharing a jug of ale in the shade", Summer, SitGround), new("eating a cold pasty", Eat),
        new("eating an oatcake and a raw leek", Eat), new("eating dried fish, it being Friday", Friday, SitGround), new("eating a boiled egg and salt", Hens, SitGround));

    public static readonly Pack AfterTable = Pack.Of(
        new("taking a nap"), new("taking a nap with their mouth open", Grey), new("picking their teeth on the doorstep", Stand, Step), new("sitting a while with their feet up"),
        new("throwing the crumbs to the hens", Hens, Stand, Step), new("washing up the bowls", Woman | Humble),
        new("bouncing a little one on their knee", Kids), new("bouncing the baby to sleep", Baby), new("wiping their bowl with bread"), new("saying a word of thanks", Pious), new("loosening their belt", Man),
        new("cracking nuts", Autumn), new("arguing about the price of salt", Wed),
        new("putting the leftovers up out of the cat's reach", Cat), new("having a splinter taken out", Company), new("telling what they heard this morning", Gossip | Company), new("dozing with an eye on the door"),
        new("shelling peas for tomorrow", Summer));

    public static readonly Pack Supper = Pack.Of(
        new("at supper: bread and broth", Humble), new("at supper: what was left of dinner", Humble), new("at supper: cheese, bread and small ale"), new("at supper: frumenty with milk", Cow), new("at supper: a coddled egg", Hens),
        new("at supper: cold goose", Rich | Sunday), new("at supper: a trout in almond milk", Rich | Friday),
        new("at supper: smoked herring", Friday), new("at supper: porridge again", Poor), new("at supper: mushrooms and barley", Autumn), new("at supper: a sheep's-head stew", Humble),
        new("at supper: worts and a marrowbone", Humble), new("at supper: pears in wine", Rich), new("at supper: bacon and peas"), new("at supper: a wing of capon", Rich), new("at supper: wafers and spiced wine", Rich),
        new("at supper: a cold pasty and a glass of red", Rich),
        new("at supper: buttered greens", Spring), new("at supper: a dish of lentils", Humble));

    // ---------------------------------------------------------------- the evening

    public static readonly Pack DayEnd = Pack.Of(
        new("washing off the day"), new("shutting up the hens", Hens, Stand, Step), new("splitting wood for the morning", Man | Humble, Hammer, Step), new("taking in the washing", Monday, Stand, Step),
        new("bringing the cow in", Cow), new("counting the day's pennies", Greedy),
        new("sitting down with a groan", Grey), new("filling the woodbox", Humble), new("being told what the children broke", Kids), new("asking how the day was", Wed), new("sharpening the kitchen knife", Humble),
        new("sweeping the step", Woman | Humble, Sweep, Step), new("talking over the fence", Sociable, Talk, Step),
        new("scolding whoever left the gate open", HotTempered | Company), new("rubbing goose grease into sore hands", Winter), new("picking caterpillars off the cabbages", Garden | Summer),
        new("nailing up a loose board", Man | Humble, Hammer, Step), new("rocking the baby", Baby),
        new("looking whether anything is left in the pot"), new("shaking the grit out of both shoes", Humble, Stand, Step), new("throwing crumbs to the sparrows", Any, Stand, Step), new("oiling a hinge that squeaks", Humble, Rub),
        new("gluing the leg back on a stool", Man | Humble), new("stacking the firewood straight", Humble, Scrub, Step), new("saying what the sky means for tomorrow", Any, Point, Step),
        new("bringing back a ladle and staying to talk", Sociable, Talk, Call), new("trimming the wicks", Humble), new("looking over what is in the larder", Woman), new("telling the cook what was wrong with dinner", Rich),
        new("having their boots pulled off", Rich), new("walking through the rooms to see that all is in order", Rich), new("reading a letter that can wait", Rich), new("being handed a cup of wine", Rich));

    public static readonly Pack Evenings = Pack.Of(
        new("telling the little ones a story", Kids), new("singing the children to sleep", Kids), new("hearing the children's prayers", Kids | Pious), new("rocking the cradle with one foot", Baby),
        new("mending by the light", Humble), new("darning a stocking", Woman | Humble), new("whittling a spoon", Man),
        new("a game of dice with the neighbours", Worldly), new("a game of merels", Any), new("singing the old songs", Cheerful), new("staring into the fire", Gloomy), new("spinning by the fire", Woman),
        new("carding wool", Woman | Winter), new("patching a pair of hose", Humble), new("carving a toy horse", Man | Kids),
        new("letting out a seam", Woman | Kids), new("telling a riddle", Company), new("telling of the great flood of their youth", Grey | Company), new("reading aloud from the saints' lives", Rich),
        new("doing the accounts by candlelight", Rich), new("playing backgammon for a silver penny", Rich), new("yawning over a book of hours", Rich), new("talking of a marriage and what it would bring", Rich | Company),
        new("having somebody play the lute", Rich), new("looking at the new tapestry by candlelight", Rich), new("soaking beans for tomorrow", Humble), new("cracking walnuts on the hearth", Autumn),
        new("roasting chestnuts", Winter), new("sitting out on the step till it is dark", Summer, SitGround, Step), new("playing a pipe on the doorstep", Summer | Man, Stand, Step),
        new("talking over a match for the eldest", Wed | Grey), new("combing for lice", Kids), new("setting the dough to rise", Thursday | Woman),
        new("drawing lots for who fetches water", Company | Humble), new("dozing over their knitting", Woman | Grey), new("talking about moving to a bigger town", Restless),
        new("showing somebody how to tie a sailor's knot", Company), new("grumbling about the landlord", Poor), new("playing cat's cradle with the youngest", Kids),
        new("telling a ghost story in a low voice", Winter | Company), new("letting the lodger tell of his travels", Lodgers), new("trying to teach the cat to beg", Cat), new("having goose grease rubbed into their back", Wed),
        new("planning tomorrow aloud", Hardworking));

    /// <summary>After supper, before it is dark, where there is a doorstep to sit on.</summary>
    public static readonly Pack Dusk = Pack.Of(
        new("sitting out on the step", SitGround), new("watching the swallows"), new("talking over the fence", Talk), new("calling the cat in", Cat, Wave), new("whittling on the doorstep", Man, SitGround),
        new("spinning in the last of the light", Woman, SitGround), new("looking at the first star", Point), new("listening to a neighbour's fiddle"), new("dancing a few steps to a neighbour's fiddle", Cheerful, Dance),
        new("breathing in the evening"), new("leaning on the half-door"), new("asking next door how the day was", Sociable, Talk), new("shelling beans on the step", Summer, SitGround),
        new("sweeping away what the day left", Sweep), new("counting the bats"), new("enjoying the evening"), new("saying good night to whoever goes by", Wave));

    /// <summary>A walk and a word, for those who are not spoken for.</summary>
    public static readonly Pack Courting = Pack.Of(
        new("walking out with somebody", Talk), new("talking by the well with somebody", Talk), new("giving somebody a ribbon"), new("being teased about somebody", Talk), new("saying something clever, too late", Talk), new("singing under a window"));

    public static readonly Pack AtTheInn = Pack.Of(
        new("drinking at the inn", Drink), new("losing three pennies at dice", Drink), new("winning at dice, for once", Cheer), new("joining in the chorus", Cheer), new("arguing about the price of wool", Talk),
        new("standing a round", Generous, Drink), new("letting others pay", Greedy, Drink),
        new("telling the one about the miller's donkey", Cheerful, Talk), new("listening to a carter's tale", Drink), new("arm-wrestling the smith's man", Man, Cheer), new("complaining about the ale and ordering more", Drink),
        new("asking the singer for another", Cheer),
        new("talking of the war", Man, Talk), new("sitting quietly over a mug", Shy, Drink), new("being kept from a fight", HotTempered, Talk), new("asking a stranger where they are from", Curious, Talk),
        new("telling secrets that are not theirs", Gossip, Talk));

    public static readonly Pack LateHome = Pack.Of(
        new("feeling for the latch in the dark"), new("taking their shoes off on the stairs"), new("being asked what time it is supposed to be", Wed), new("walking into the table"), new("drinking water out of the jug"),
        new("singing under the blanket", Cheerful), new("promising it was only two mugs"));

    private static readonly Pack Locking = Pack.Of(
        new("bolting the door"), new("putting up the shutters", Stand, Step), new("dropping the bar across the door"), new("looking under the bed", Timid), new("putting out the cat", Cat, Stand, Step),
        new("checking on the cow", Cow), new("trying the door once more", Timid), new("locking the strongbox", Rich),
        new("calling in the last of the children", Kids, Wave, Step));
    private static readonly Pack Embers = Pack.Of(
        new("covering the fire for the night"), new("raking the embers together", Humble), new("blowing out the candle ends", Greedy), new("hanging wet boots by the embers", Winter), new("setting the pot to soak", Humble),
        new("checking the fire once more"), new("pinching out the rushlight"), new("putting tomorrow's sticks to dry", Humble));
    private static readonly Pack Bedside = Pack.Of(
        new("saying their prayers", Pious, Kneel), new("washing their feet"), new("shaking the fleas out of the blanket"), new("tucking in the little ones", Kids), new("putting a hot stone in the bed", Winter),
        new("folding tomorrow's clothes"), new("naming everybody they love in one prayer", Gentle), new("rubbing their knees", Grey),
        new("hanging up their Sunday best", Sunday), new("counting what is in the purse under the pillow", Greedy), new("unlacing by the last of the light"), new("saying half a prayer and yawning"));
    private static readonly Pack Whispers = Pack.Of(
        new("whispering in bed", Wed), new("laughing at something in the dark", Wed | Cheerful), new("making up after a cross word", Wed | HotTempered), new("lying awake, adding up what they owe", Poor),
        new("listening to the night watch go by"), new("listening to the mice"),
        new("thinking of somebody", Young | Unwed), new("listening to the wind in the thatch"), new("feeling with one foot for the cradle", Baby), new("being told to stop snoring", Wed), new("turning over the day"),
        new("lying awake over a small thing", Gloomy), new("making plans they will not remember", Restless));

    /// <summary>One of each from the fire to the pillow.</summary>
    public static readonly Pack[] Night = [Locking, Embers, Bedside, Whispers];

    // ---------------------------------------------------------------- with others

    public static readonly Pack Shopping = Pack.Of(
        new("haggling", Talk), new("buying what the house needs"), new("looking over the wares"), new("asking what it costs", Talk), new("counting out pennies", Rub),
        new("complaining about the weight", Talk), new("pointing at the better ones", Point), new("waiting to be served"), new("hearing the news over the counter", Talk),
        new("walking off, to be called back", Wave), new("putting it all in the basket"), new("comparing with the stall next door", Point), new("letting nobody push in front"));

    public static readonly Pack Chatting = Pack.Of(
        new("trading gossip", Gossip, Talk), new("passing the time of day", Talk), new("talking about the price of eggs", Talk), new("hearing who is to marry whom", Talk), new("talking about the weather as if it were news", Talk),
        new("laughing about the new priest's ears", Talk), new("complaining about somebody's dog", Talk),
        new("comparing bad backs", Grey, Talk), new("telling how it used to be", Grey, Talk), new("praising other people's children", Kids, Talk), new("telling a long dream", Talk), new("being told a secret", Talk),
        new("nearly telling a secret", Gossip, Talk), new("wondering about the stranger at the inn", Curious, Talk), new("agreeing that everything gets dearer", Talk),
        new("saying they really must be going", Talk), new("still talking", Talk), new("planning a visit to the shrine", Pious, Talk), new("telling the one about the bishop's mule", Cheerful, Talk), new("grumbling about the alderman", Gloomy, Talk));

    public static readonly Pack AfterChurch = Pack.Of(
        new("talking after church", Talk), new("saying good day to the whole parish", Talk), new("looking at who wears what", Talk), new("asking after everybody's mother", Talk), new("saying it was a fine sermon", Pious, Talk),
        new("asking what the sermon was about", Worldly, Talk), new("making plans for the afternoon", Talk));

    public static readonly Pack Disputing = Pack.Of(
        new("disputing the lecture", Talk), new("proving that black is white", Talk), new("quoting the same book at one another", Talk), new("arguing whether a dog has a soul", Talk), new("comparing notes", Talk),
        new("doing the master's voice", Young, Cheer), new("talking about supper in Latin", Talk), new("putting off going back to their books", Talk));

    // ---------------------------------------------------------------- Sundays and saints' days

    /// <summary>In church, from the porch to the blessing.</summary>
    public static readonly Pack Mass = Pack.Of(
        new("trying to follow the sermon", Kneel), new("singing the responses", Kneel), new("nodding off behind a pillar", Kneel), new("looking at the painted saints", Kneel), new("lighting a candle", Kneel),
        new("queueing for the blessed bread", Kneel), new("thinking about dinner in church", Kneel), new("counting who is missing from church", Gossip, Kneel),
        new("saying a prayer for the crops", Kneel), new("saying a prayer for somebody far away", Kneel), new("shifting from one knee to the other", Grey, Kneel), new("keeping a child quiet in church", Kids, Kneel),
        new("singing a little too loud in church", Cheerful, Kneel), new("whispering in church", Young, Kneel));

    public static readonly Pack AtRest = Pack.Of(
        new("sleeping in their chair"), new("trying the pull of an old bow", Man, Stand, Step), new("showing a boy how to string a bow", Man, Talk, Step), new("playing bowls in the lane", Man, Stand, Step),
        new("sitting in the sun", SitGround, Step), new("doing nothing at all", Lazy, SitGround, Step),
        new("mending what must not be seen mended on a Sunday", Hardworking), new("having the family to visit"), new("teaching the youngest to walk", Baby), new("playing blind man's buff with the children", Kids),
        new("showing the children how to make a whistle", Kids, SitGround, Step), new("dancing to a neighbour's fiddle", Cheerful, Dance, Step),
        new("throwing dice against the wall", Worldly, Crouch, Step), new("reading the one book in the house", Rich), new("saying the rosary", Pious, Kneel), new("talking about the sermon", Pious, Talk, Step),
        new("talking about who was not in church", Gossip, Talk, Step), new("trying a new song"), new("planting a row of beans", Garden | Spring, Scrub, Step),
        new("picking apples", Garden | Autumn), new("gathering elderflower", Woman | Summer), new("sorting ribbons", Woman | Young), new("whittling pegs for the week"), new("writing up what they owe and are owed", Greedy),
        new("watching the pot and the street", Woman), new("a long talk about nothing", Sociable, Talk, Step),
        new("walking round the garden", Garden), new("brushing the cow", Cow), new("counting the weeks to the fair", Young), new("eating honey cake", Rich), new("arguing over a game of merels"),
        new("letting their hair dry by the fire", Woman), new("cutting a child's hair round a bowl", Kids, Stand, Step), new("oiling their boots", Winter),
        new("remembering the dead at the table", Grey), new("singing rounds with the neighbours", Sociable, Cheer, Step), new("feeding the birds", Gentle, Stand, Step));

    public static readonly Pack AtTheButts = Pack.Of(
        new("at the butts after mass, shooting at a straw man", Shoot), new("missing the mark and blaming the wind", Shoot), new("shooting for a goose", Shoot), new("fetching arrows out of the hedge"), new("betting a penny on the next shot", Talk));

    public static readonly Pack AtTheFair = Pack.Of(
        new("dancing in the street", Dance), new("watching a stilt walker", Cheer), new("eating a honey cake", Eat), new("eating a sausage off a stick", Eat), new("drinking new ale", Drink),
        new("cheering at a wrestling match", Cheer), new("dancing with somebody else's aunt", Cheerful, Dance), new("watching the play of Noah and his wife", Cheer),
        new("throwing balls at a pyramid of pots"), new("having their fortune told", Talk), new("looking at a two-headed calf", Curious), new("losing sight of the children", Kids, Point), new("buying a ribbon", Woman),
        new("betting on a race of geese", Cheer), new("laughing at a fool on a donkey", Cheer), new("singing with their arm round a stranger", Cheer),
        new("talking to a cousin not seen since last year", Talk), new("walking behind the saint in the procession"), new("holding up a child to see", Kids), new("saying it was better last year", Grey, Talk));
}
