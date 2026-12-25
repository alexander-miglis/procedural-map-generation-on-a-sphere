using static PlanetGen.Core.Society.Doing;
using static PlanetGen.Core.Society.If;
using static PlanetGen.Core.Society.Where;

namespace PlanetGen.Core.Society;

/// <summary>What the children are at, from the cradle to the master's bench.</summary>
internal static class Small
{
    /// <summary>One and two years old.</summary>
    public static readonly Pack Cradle = Pack.Of(
        new("crying for milk"), new("being rocked"), new("sleeping, one fist in the air"), new("being swaddled again"), new("looking at the fire"), new("chewing on a wooden ring"), new("being carried about"),
        new("crawling under the table"), new("pulling the cat's tail", Cat), new("laughing at a spoon"), new("standing up and sitting down again"),
        new("being washed in a bowl"), new("eating pap"), new("spitting out pap"), new("asleep on somebody's arm"), new("holding on to a skirt"), new("saying a word that nobody knows"), new("being sung to"), new("banging a pot"),
        new("playing with a shoe"));

    /// <summary>Three and four.</summary>
    public static readonly Pack Toddler = Pack.Of(
        new("being dressed"), new("stirring an empty pot"), new("playing under the table"), new("asking why"), new("asking why again"), new("building a tower of bobbins"), new("having a nap"), new("being told not to touch"),
        new("feeding the cat under the table", Cat), new("wearing father's hat"), new("singing one line over and over"), new("eating bread and dripping"),
        new("chasing a hen round the room", Hens), new("hiding where everybody can see them"), new("having their nose wiped"), new("riding on somebody's back"), new("helping with the sweeping"),
        new("looking for the wooden horse"), new("being told a story"), new("crying over a bump"), new("showing everybody the bump"), new("looking out from behind a skirt"), new("lining up beans"), new("asleep under the table"));

    public static readonly Pack Waking = Pack.Of(
        new("being called for the first time"), new("being called for the third time"), new("pulling the blanket over their head"), new("awake before anybody else"), new("telling a dream nobody listens to"),
        new("kicking whoever shares the bed"), new("looking for their shirt"), new("hopping on the cold floor", Winter), new("counting their loose teeth", Little),
        new("asking whether it is a feast day"));

    public static readonly Pack Washing = Pack.Of(
        new("having their face washed"), new("being told to wash again"), new("having their hair combed and shouting"), new("having their hair plaited", Woman), new("putting their shoes on the wrong feet", Little),
        new("lacing up their own shoes", Big), new("splashing more than washing"), new("saying morning prayers in one breath"), new("putting on their Sunday shirt", Sunday), new("being inspected behind the ears", Sunday),
        new("looking for the other stocking"));

    public static readonly Pack Breakfast = Pack.Of(
        new("at breakfast: porridge"), new("at breakfast: bread and dripping"), new("at breakfast: bread and milk", Cow), new("at breakfast: an oatcake with honey"), new("at breakfast: the end of the loaf"),
        new("at breakfast: an egg, shared", Hens), new("at breakfast: a baked apple", Autumn), new("at breakfast: whatever is left", Poor), new("at breakfast: white bread and butter", Rich));

    public static readonly Pack Chores = Pack.Of(
        new("feeding the hens", Hens, Stand, Step), new("looking for eggs in the straw", Hens, Scrub, Step), new("bringing in wood"), new("sweeping the step", Sweep, Step), new("minding the baby", Baby),
        new("taking slops to the pig", Pig, Stand, Step), new("letting the cat in", Cat), new("being sent back for the lid"), new("fetching a dropped spoon from under the table"), new("blowing on the embers"),
        new("holding the wool while it is wound"), new("shelling peas", Summer, SitGround, Step), new("scaring the sparrows off the seedbed", Garden | Spring, Wave, Step), new("rubbing the pewter", Rich),
        new("setting out the bowls"), new("running to ask next door what hour it is", Talk, Step), new("carrying a jug with both hands"), new("scraping carrots"), new("hanging up the washing on tiptoe", Monday, Stand, Step),
        new("licking out the bowl"),
        new("picking stones out of the lentils"), new("shutting the garden gate", Garden, Stand, Step));

    public static readonly Pack BeforeTable = Pack.Of(
        new("waiting for dinner with an empty stomach"), new("being sent back to wash their hands"), new("laying out the spoons"), new("stealing a crust before dinner"), new("telling what they have been up to"),
        new("not telling what they have been up to"), new("being asked how one gets that dirty"), new("sniffing under the lid of the pot"), new("chasing round the table and being stopped"),
        new("showing a frog to the family", Spring), new("asking whether it is ready yet"));

    public static readonly Pack Table = Pack.Of(
        new("at dinner: pottage"), new("at dinner: bread and broth"), new("at dinner, kicking the table leg"), new("at dinner: beans, eaten one at a time"), new("at dinner, telling about a dead rat"),
        new("at dinner: salt fish, with a face", Friday), new("at dinner: a chicken leg each", Sunday), new("at dinner: turnips under protest"), new("at dinner, elbows off the table"), new("at dinner: seconds, if there are any"),
        new("at dinner: curds with berries", Summer), new("at dinner: pie, the bigger half", Rich));

    public static readonly Pack AfterTable = Pack.Of(
        new("being told to sit still for a moment"), new("asleep over the bowl", Little), new("feeding a crust to the dog under the table"), new("asking to get down from the table"), new("having the splinter taken out"),
        new("wiping their mouth on their sleeve"), new("whittling a boat", Big | Man), new("sewing a dress for a doll", Woman), new("counting marbles of clay"), new("showing a scab"), new("washing the bowls", Big));

    public static readonly Pack Supper = Pack.Of(
        new("at supper: bread and milk"), new("at supper: porridge"), new("at supper: soup"), new("at supper: a piece of cheese"), new("at supper, talking with their mouth full"), new("at supper: the crusty end"),
        new("at supper, falling asleep over the spoon", Little), new("at supper: pears from the garden", Garden | Autumn));

    public static readonly Pack Evening = Pack.Of(
        new("telling about the day, all at once"), new("being asked where that hole came from"), new("playing with the cat by the fire", Cat), new("listening to a story about a wolf"),
        new("listening to a story about a clever goose"), new("roasting an apple on a string", Autumn), new("playing cat's cradle"), new("riding a broom round the table", Little), new("carving their name in the bench", Big),
        new("making shadows on the wall"),
        new("learning to knit", Woman), new("learning to tie a knot", Man), new("asking for one more story"), new("guessing riddles"), new("quarrelling over who sits nearest the fire", Winter),
        new("singing a round with the family"), new("sorting treasures: a feather, a nail, a snail shell"), new("making a whistle", Spring), new("catching a moth", Summer), new("trying to stay up"), new("having their hair combed for lice"));

    public static readonly Pack Bedtime = Pack.Of(
        new("being washed for bed"), new("saying prayers for everybody and the dog"), new("asking for a drink of water"), new("being tucked in"), new("whispering under the blanket"), new("being told to be quiet now"),
        new("afraid of what is under the bed", Little), new("telling the little ones a ghost story", Big), new("counting sheep and losing count"), new("being sung to sleep", Little));

    /// <summary>When there is no game to be had.</summary>
    public static readonly Pack Yard = Pack.Of(
        new("at play in the yard"), new("building a dam in the yard"), new("digging for treasure in the yard"), new("teaching the hen to jump", Hens), new("lying in wait for an ant"), new("making a mud pie"),
        new("being king of the woodpile"), new("throwing stones at a pot"), new("looking for snails"), new("playing alone, both sides"), new("climbing where they should not"), new("talking to the pig", Pig));

    public static readonly Pack Poorly = Pack.Of(
        new("in bed with a cough"), new("being given something bitter on a spoon"), new("asleep with a hot face"), new("watching flies on the ceiling"), new("being brought broth in bed"), new("saying they are quite well again"),
        new("playing with two sticks on the blanket"), new("having a cold cloth on their forehead"));

    public static readonly Pack Helping = Pack.Of(
        new("helping in the house"), new("spinning by the hearth", Woman), new("winding yarn", Woman), new("rocking the baby", Baby), new("turning the spit"), new("chopping herbs", Big), new("stirring the pot and tasting"),
        new("splitting kindling", Man | Big), new("carrying in turves", Man), new("stitching a seam and unpicking it", Woman), new("cleaning knives with ash"), new("peeling onions and crying"), new("sweeping under the bed"),
        new("minding the pot while mother is out"), new("dropping a bowl"), new("explaining about the bowl"), new("learning to mend a net", Man), new("plucking a pigeon"), new("grinding pepper", Rich));

    /// <summary>Wherever their mother is.</summary>
    public static readonly Pack Skirts = Pack.Of(
        new("at their mother's skirts"), new("asking when they are going home"), new("carrying the little basket"), new("hiding behind their mother"), new("holding on to an apron"), new("saying good day when told to"),
        new("pulling at their mother's sleeve"), new("playing with two pebbles while mother talks"), new("asking what that is"), new("helping, in their way"), new("counting everybody's shoes"), new("getting under everybody's feet"),
        new("being told to stand still"));

    // ---------------------------------------------------------------- games

    /// <summary>What can be said of a game while it goes on, whoever it is of them.</summary>
    public static Pack Game(Play kind) => kind switch
    {
        Play.Tag => Tag, Play.Hoops => Hoops, Play.Horses => Horses, Play.Ring => Ring, Play.Swords => Swords, Play.Bones => Bones, Play.Ball => Ball, Play.Doll => Doll, Play.Crows => Crows, Play.Flock => Flock, Play.Choir => Psalm, _ => Lesson
    };

    private static readonly Pack Tag = Pack.Of(new("playing tag"), new("counting out who is it"), new("arguing whether that was a touch"), new("running for dear life"), new("dodging round a cart"),
        new("out of breath and laughing"), new("shouting that it does not count"), new("chasing the slowest one"), new("playing one last round of tag"));
    private static readonly Pack Hoops = Pack.Of(new("bowling a hoop"), new("racing hoops to the corner"), new("steering a hoop round a puddle"), new("running after a hoop that ran off"), new("trying to keep two hoops up"),
        new("betting on whose hoop falls first"), new("bowling a hoop between two old women"));
    private static readonly Pack Horses = Pack.Of(new("riding a hobby horse"), new("galloping to the wars"), new("racing hobby horses"), new("being a knight, and also the horse"), new("bringing a letter to the king"),
        new("jumping a stick on a hobby horse"), new("watering the hobby horse"));
    private static readonly Pack Ring = Pack.Of(new("dancing in a ring"), new("singing the one about the fox"), new("going round and round till they are dizzy"), new("singing louder than the others"),
        new("falling down laughing in the ring"), new("starting the ring again from the beginning"));
    private static readonly Pack Swords = Pack.Of(new("fighting a duel with wooden swords"), new("storming a castle made of barrels"), new("arguing about who is dead"), new("defending the bridge against everybody"),
        new("being the wicked baron"), new("dying nobly and getting up again"), new("sparing the life of an enemy"), new("fighting for the king's crown"));
    private static readonly Pack Bones = Pack.Of(new("playing at knucklebones"), new("throwing five and catching three"), new("winning a button at knucklebones"), new("losing a button at knucklebones"),
        new("blowing on the knucklebones for luck"), new("looking for the bone that rolled away"));
    private static readonly Pack Ball = Pack.Of(new("kicking a ball about"), new("kicking the ball at a door and running"), new("passing the ball on"), new("arguing whether it was a goal"), new("calling for the ball"),
        new("trying a kick off the wall"), new("picking who is on whose side"), new("blowing up the bladder again"));
    private static readonly Pack Doll = Pack.Of(new("minding a doll on the doorstep"), new("putting a doll to bed"), new("scolding a doll"), new("marrying a doll to a spoon"), new("feeding a doll porridge"),
        new("telling a doll a secret"), new("making a doll a hat out of a leaf"));
    private static readonly Pack Crows = Pack.Of(new("scaring the crows off the corn"), new("running at the crows with both arms out"), new("shouting till they are hoarse"), new("throwing clods at the crows"),
        new("having words with a crow"), new("eating bread and cheese out of their pocket"), new("singing to pass the time"), new("counting crows"), new("running to the far end of the field"), new("watching a hare sit still"));
    private static readonly Pack Flock = Pack.Of(new("minding the sheep"), new("bringing back the ewe that always goes off"), new("counting the sheep"), new("counting the sheep again"), new("whistling to the sheep"),
        new("eating bread and cheese out of their pocket"), new("giving all the sheep names"), new("driving the sheep to better grass"), new("plaiting a rush whip"), new("telling the sheep what they would do as king"), new("looking for a lamb"));
    public static readonly Pack Lesson = Pack.Of(new("learning letters"), new("saying the Our Father in chorus"), new("reciting the alphabet, all but Q"), new("spelling out a psalm"), new("adding up apples"),
        new("being told to sit up"), new("whispering behind the hornbook"), new("looking out at the sky"), new("learning who killed the dragon"), new("being asked just when they were not listening"), new("tracing letters with a finger"),
        new("learning stitches", Woman), new("saying it once more, but louder"), new("waiting for the bell"));
    public static readonly Pack Psalm = Pack.Of(new("practising a psalm"), new("singing the high part"), new("holding a long note"), new("singing the wrong verse"), new("starting the psalm again from the top"));
    public static readonly Pack Teaching = Pack.Of(new("teaching the children their letters"), new("hearing the alphabet"), new("asking the one who is not listening"), new("taking a snail away from somebody"),
        new("telling them of the dragon"), new("teaching them to add"), new("separating two on the front form"), new("correcting a hornbook"), new("explaining it for the fourth time"), new("having them say the Our Father"));
    public static readonly Pack TeachingToSing = Pack.Of(new("teaching the boys to sing"), new("beating time for the choir"), new("asking for it once more, and lower"), new("humming the first note"));

    // ---------------------------------------------------------------- to and fro

    public static readonly Pack AtTheWell = Pack.Steps(new("drawing water"), new("looking down the well"), new("shouting into the well and waiting"), new("waiting behind the big ones"), new("catching the rope"),
        new("filling the pail too full"), new("drinking out of their hands", Drink));
    public static readonly Pack WithWater = Pack.Steps(new("bringing the water in"), new("spilling half of it on the step"), new("emptying the pail into the barrel"), new("changing hands and blowing on them"),
        new("being told one more should do"), new("wringing out a wet shoe"));
    public static readonly Pack AfterSticks = Pack.Steps(new("gathering sticks", Scrub), new("breaking sticks over their knee"), new("pulling a branch out of a hedge"), new("finding a stick that is really a sword", Boast),
        new("looking under a cart for chips", Scrub), new("tying up a bundle", Scrub));
    public static readonly Pack WithSticks = Pack.Steps(new("bringing in sticks for the fire"), new("stacking sticks by size"), new("keeping back the best stick"), new("picking bark out of their sleeves"),
        new("being told those are green"), new("counting bundles"));

    // ---------------------------------------------------------------- learning a trade

    public static readonly Pack AtTheBench = Pack.Steps(
        new("sweeping the shop", Sweep), new("watching how it is done"), new("handing over the tools"), new("holding the other end"), new("being shown it once more"), new("trying it on a scrap", Hammer),
        new("doing the dull part", Sweep), new("picking up what fell", Scrub), new("spoiling a piece and hiding it"), new("being asked where that piece went"), new("grinding a blade", Rub),
        new("minding the shop for a moment"), new("measuring twice, as told"), new("doing it over again", Hammer), new("being told it will do"), new("tidying the bench"));
    public static readonly Pack AtTheForge = Pack.Steps(
        new("blowing the bellows", Rub), new("holding the work steady"), new("shovelling charcoal", Sweep), new("counting nails into a box"), new("holding a horse's head"), new("stepping back from the sparks"),
        new("trying the small hammer", Hammer), new("carrying water for the quenching"), new("sorting old iron"), new("sweeping up scale", Sweep), new("learning the colours of hot iron"),
        new("wiping soot across their face"), new("straightening bent nails", Hammer), new("being told to keep the fire even"));
    public static readonly Pack AtTheStall = Pack.Steps(
        new("sweeping before the stall", Sweep), new("minding the stall"), new("setting out the wares"), new("calling out what there is to buy"), new("counting out change on their fingers"), new("wrapping things up"),
        new("watching a boy who watches the stall"), new("fetching more from under the table", Scrub), new("carrying a basket for an old customer"), new("shooing off a dog", Wave), new("learning to weigh fairly"),
        new("learning to weigh well"), new("being told to smile"), new("eating what cannot be sold", Eat));

    // ---------------------------------------------------------------- nobody's children

    public static readonly Pack Begging = Pack.Of(
        new("begging for bread", Beg), new("asking for the crust", Beg), new("holding out a cap", Beg), new("looking hungry, which they are", Beg), new("singing for a farthing", Beg), new("being given an apple", Beg),
        new("sharing a crust with a dog", SitGround), new("sitting against a wall", SitGround), new("counting two farthings", SitGround), new("telling a goodwife they have had no breakfast", Beg), new("warming their feet on a grating", SitGround),
        new("drawing in the dust with a stick", SitGround));
    public static readonly Pack Astray = Pack.Of(
        new("hanging about where purses are open"), new("looking at pies"), new("running an errand for a farthing"), new("holding a horse for a farthing"), new("picking up what falls off the stalls", Scrub),
        new("being chased off by a stallkeeper"), new("walking behind a fat man, the way he walks"), new("sharing a stolen apple", Eat), new("knowing nothing about it"), new("listening to a singer without paying"),
        new("keeping an eye out for the watch"));
    public static readonly Pack Loose = Pack.Of(
        new("waking up hungry"), new("shaking the straw out of their hair"), new("asking next door for a crust"), new("tying a rag round a cut toe"), new("drinking from the rain barrel"), new("warming their feet on the cat"),
        new("going out before anybody asks where"));
    public static readonly Pack Roaming = Pack.Of(
        new("kicking a cabbage stalk down the street"), new("sitting on somebody's step", SitGround), new("teasing a goose from behind a gate", Wave), new("looking down through a cellar grating", Scrub),
        new("asking for a crust at a back door", Beg), new("walking behind a cart for what falls off"), new("throwing stones at a weathercock"), new("sleeping against a warm wall", SitGround),
        new("whistling through a straw"), new("balancing along a wall"), new("pulling faces at the schoolboys", Wave), new("fishing for a farthing in the gutter", Scrub), new("holding a horse for a farthing"),
        new("sharing a stolen apple", Eat), new("playing at knucklebones, left hand against right", Crouch), new("watching a smith through the door"),
        new("saying that it was somebody else", Point), new("making friends with a dog"));
    public static readonly Pack Hiding = Pack.Of(
        new("counting what the day brought"), new("hiding a farthing in a wall"), new("telling a tall story to the smaller ones"), new("eating the last of the crust"), new("saying where they were, and leaving some of it out"),
        new("getting a clip round the ear"), new("looking for the warm place in the straw"));
}

/// <summary>Something that happens to a house, and is talked about for three days.</summary>
/// <param name="Needs">What has to be so for it to happen there.</param>
internal sealed record Tale(If Needs, Bit[] First, Bit[] Second, Bit[] Third)
{
    public Bit[] On(int day) => day == 0 ? First : day == 1 ? Second : Third;

    public static readonly Tale[] All =
    [
        new(Any, [new("hearing that a cousin is to be married"), new("reckoning what a wedding present costs"), new("asking who else is invited", Talk, Step)], [new("baking for the cousin's wedding"),
        new("taking in the good gown for the wedding", Woman), new("learning a wedding song")],
                 [new("telling how the bride cried"), new("humming the wedding dance"), new("sleeping off the wedding ale")]),
        new(Any, [new("hearing that next door has had a boy"), new("sending over a caudle for the mother"), new("holding the neighbour's new baby")], [new("choosing a christening spoon"),
        new("stitching a cap for the neighbour's baby", Woman), new("being asked to stand godfather", Man)],
                 [new("back from a christening, with cake"), new("saying the baby has the father's ears"), new("toasting the neighbour's boy")]),
        new(Any, [new("hearing that the old man across the way is dead"), new("sitting up with the dead man's widow"), new("remembering a good turn he did them")], [new("at the wake, eating the dead man's ham"),
        new("telling a funny story at the wake"), new("carrying a corner of the coffin", Man)],
                 [new("bringing soup to the widow"), new("wondering who will get his house"), new("quiet, thinking of the funeral")]),
        new(Any, [new("quarrelling with next door over a gutter", Talk, Step), new("telling everybody about the gutter"), new("not saying good day to next door", Stand, Step)], [new("still not speaking to next door"),
        new("measuring the gutter with a string", Scrub, Step), new("practising what they will say about the gutter")],
                 [new("making it up with next door", Talk, Step), new("sharing a jug with next door over the gutter"), new("mending the gutter together", Hammer, Step)]),
        new(Poor, [new("counting the rent and coming up short"), new("hiding from the rent man"), new("turning out every pocket")], [new("asking a brother for the loan of a shilling"), new("selling the second kettle"),
        new("being lectured about money")],
                  [new("paying the rent man, in very small coins", Talk, Step), new("sleeping well for once"), new("buying back the kettle")]),
        new(Lodgers, [new("telling the lodger the rent was due Monday"), new("listening for the lodger on the stairs"), new("counting what the lodger eats")], [new("asking the lodger again"), new("hearing the lodger's sad story"),
        new("half believing the lodger")],
                     [new("being paid by the lodger, in fish"), new("forgiving the lodger a week"), new("wondering where the lodger got it")]),
        new(Cow, [new("sitting up with a sick cow"), new("feeling the cow's ears"), new("asking what helps a cow with colic", Talk, Step)], [new("pouring ale and herbs into the cow"),
        new("walking the cow up and down", Stand, Step), new("saying a prayer over the cow")],
                 [new("telling everybody the cow is up again", Talk, Step), new("giving the cow the best of the hay"), new("drinking the first good milk")]),
        new(Any, [new("getting a letter and looking for somebody to read it", Talk, Step), new("having the letter read twice"), new("crying a little over a letter")], [new("thinking what to answer"),
        new("telling the neighbours what was in the letter", Talk, Step), new("keeping the letter behind the salt box")],
                 [new("having an answer written"), new("asking who travels that way", Talk, Step), new("reading the letter once more, upside down")]),
        new(Any, [new("falling on the neck of a brother home from sea"), new("frying everything there is for a guest"), new("making up a bed on the settle")], [new("hearing about whales"),
        new("showing a brother all that has changed"), new("admiring a shell from the end of the world")],
                 [new("seeing a brother off", Wave, Step), new("putting the shell on the shelf"), new("finding the house very quiet")]),
        new(Any, [new("looking everywhere for a lost purse"), new("turning out the bedstraw for the purse"), new("asking who was in the house")], [new("praying to Saint Anthony about the purse"),
        new("looking askance at the neighbour's boy"), new("walking the same street with their eyes down", Scrub, Step)],
                 [new("finding the purse in their other hood"), new("saying nothing to the neighbour's boy"), new("putting a penny in the box for Saint Anthony")]),
        new(Pig, [new("chasing the pig out of the neighbour's garden", Wave, Step), new("paying for three cabbages"), new("mending the sty", Hammer, Step)], [new("looking at the pig and thinking of bacon"),
        new("hearing about the cabbages again", Talk, Step), new("fattening the pig on acorns")],
                 [new("finding the pig in the kitchen"), new("tying the gate shut twice", Stand, Step), new("admiring the pig over the fence", Talk, Step)]),
        new(Kids, [new("holding a child with a fever"), new("sending for the herbalist"), new("putting cold cloths on a small forehead")], [new("sitting up with a sick child"), new("spooning broth into a sick child"),
        new("promising a candle if the child gets well")],
                  [new("hearing the child ask for pie"), new("lighting the candle they promised"), new("sleeping at last, sitting up")]),
        new(Any, [new("finding the roof leaks over the bed"), new("putting a pot under the drip"), new("looking up at the roof from outside", Point, Step)], [new("listening to the drip"),
        new("asking a thatcher what he would want for it", Talk, Step), new("moving the bed again")],
                 [new("handing straw up to the thatcher", Stand, Step), new("telling the thatcher how to do it", Point, Step), new("lying dry and looking at the new patch")]),
        new(Kids, [new("finding that the eldest has cut off the cat's whiskers"), new("asking all the children who did it"), new("getting four different answers")], [new("having a word with the schoolmaster"),
        new("making the eldest sweep for a week"), new("trying not to laugh about it")],
                  [new("telling the story to everybody", Talk, Step), new("letting the eldest off"), new("finding a frog in the bread bin")]),
        new(Wed, [new("quarrelling over nothing"), new("slamming every door there is"), new("talking to each other through the cat")], [new("saying sorry first"), new("finding the good cheese on the table, unasked"),
        new("remembering what it was about, and laughing")],
                 [new("holding hands on the doorstep", Stand, Step), new("telling the children how they met"), new("agreeing who was right")]),
        new(Any, [new("buying a goose at a very good price"), new("being hissed at by a goose"), new("building the goose a pen", Hammer, Step)], [new("being kept awake by a goose"),
        new("apologising to the neighbours for the goose", Talk, Step), new("getting out of the goose's way")],
                 [new("deciding the goose is for Sunday"), new("being unable to do it"), new("giving the goose a name")]),
        new(Unwed, [new("putting on a clean shirt for no reason"), new("asking a friend what to say"), new("walking past the same door three times")], [new("remembering every word that was said"),
        new("writing a verse and burning it"), new("being teased at the table")],
                    [new("choosing a ribbon and hiding it"), new("smiling into the soup"), new("asking what a cottage costs")]),
        new(Any, [new("breaking a tooth on a crust"), new("tying a clove to a sore tooth"), new("being told to have it out")], [new("standing before the barber's door and turning round"), new("holding a hot stone to their cheek"),
        new("eating on one side only")],
                 [new("showing the tooth to everybody", Talk, Step), new("talking with a cloth in their mouth"), new("eating soup, and proud of it")]),
        new(Rich, [new("showing the glazier where the window goes", Point, Step), new("telling the neighbours it is real glass"), new("asking what it costs, and sitting down")], [new("watching the glazier"),
        new("letting the neighbours look through the glass"), new("wiping fingerprints off the new window")],
                  [new("hearing a ball go through the new window"), new("asking who that ball belongs to", Point, Step), new("sending for the glazier")]),
        new(Any, [new("being called as a witness about a horse"), new("trying to remember the horse"), new("brushing the coat for the hearing")], [new("swearing it was a brown horse"),
        new("hearing the other side swear it was grey"), new("waiting in the hall for the judge")],
                 [new("telling what the judge said", Talk, Step), new("still sure it was brown"), new("drinking the witness money")]),
        new(Any, [new("getting a kitten from a cousin"), new("picking a name for the kitten"), new("pulling the kitten out of a boot")], [new("darning what the kitten did to the curtain"), new("showing the kitten a mouse"),
        new("sleeping with a kitten on their face")],
                 [new("finding the kitten in the dough trough"), new("saying the kitten has to go"), new("giving the kitten the cream")])
    ];
}
