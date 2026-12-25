using static PlanetGen.Core.Society.Doing;
using static PlanetGen.Core.Society.If;
using static PlanetGen.Core.Society.Where;

namespace PlanetGen.Core.Society;

/// <summary>What those are at who have no bench: in the fields, under a load, in the house, in church, on watch, on the street.</summary>
internal static class Livings
{
    // ---------------------------------------------------------------- the house

    /// <summary>Every weekday has its own work.</summary>
    public static readonly Pack[] Week =
    [
        Pack.Through(new("sorting the wash"), new("soaking the linen in lye"), new("scrubbing shirts at the tub", Scrub, Step), new("beating the wash with a paddle", Hammer, Step), new("rinsing, with red hands"),
            new("wringing a sheet with a daughter", Rub, Step), new("spreading the wash on the hedge", Stand, Step),
                   new("keeping the hens off the sheets", Hens, Wave, Step), new("feeling whether it is dry", Step), new("folding sheets")),
        Pack.Through(new("smoothing yesterday's linen"), new("darning the elbows of a shirt"), new("sewing on what came off in the wash"), new("cutting a child's gown out of an old one", Kids), new("sorting rags"),
            new("turning a sheet sides to middle"), new("mending by the open door", SitGround, Step), new("putting lavender in the chest"), new("letting down a hem")),
        Pack.Through(new("looking what the larder is short of"), new("counting out the market money"), new("putting by what will keep"), new("salting a piece of bacon"), new("rendering fat"), new("hanging up onions"),
            new("hiding the honey"), new("skimming the milk", Cow), new("putting eggs down in ash", Hens), new("making a tart of whatever was cheap")),
        Pack.Through(new("scouring the pots with sand", Scrub, Step), new("rubbing the kettle bright"), new("washing down the table"), new("carrying out the ashes", Stand, Step), new("sweeping the soot out of the chimney"),
            new("brewing a small barrel for the house"), new("turning out a chest"), new("whitening the hearth"), new("making candles out of ends"), new("sweeping cobwebs out of the corners")),
        Pack.Through(new("heating the oven"), new("kneading the week's bread"), new("waiting for the dough to rise"), new("marking the loaves with a cross"), new("carrying loaves to the bakehouse", Bakery),
            new("slapping a hand that reaches for the crust", Kids), new("cleaning a fish"), new("setting bread to cool on the sill", Stand, Step), new("scraping out the trough"), new("baking an apple in the last of the heat")),
        Pack.Through(new("scrubbing the floor"), new("strewing fresh rushes"), new("beating out the old rushes", Sweep, Step), new("scrubbing the step", Scrub, Step), new("filling the big tub for everybody's bath"),
            new("washing the children, smallest first", Kids), new("plucking a hen for tomorrow", SitGround, Step), new("laying out clean linen for Sunday"), new("brushing the good cloaks"),
                   new("polishing the pewter")),
        Pack.Through(new("making sure everybody is fit to be seen"), new("putting the meat on before church"), new("pinning a ribbon on somebody small", Kids), new("laying the good cloth"), new("putting flowers in a jug", Spring),
            new("wrapping up a plate for a sick neighbour", Generous), new("showing a guest to the good chair"), new("putting the good cloth away again"))
    ];

    public static readonly Pack Housework = Pack.Of(
        new("sweeping the doorstep", Sweep, Step), new("beating out the rushes", Sweep, Step), new("spinning by the door", SitGround, Step), new("a word with the neighbour", Talk, Step),
        new("weeding the leeks", Garden, Scrub, Step), new("picking beans", Garden | Summer), new("feeding the hens again", Hens, Stand, Step),
        new("churning butter", Cow), new("pressing a cheese", Cow), new("boiling bones for broth"), new("chopping herbs"), new("rocking the cradle", Baby), new("nursing the baby", Baby),
        new("walking a crying child up and down", Baby, Stand, Step), new("tying up a scraped knee", Kids), new("calling the children in", Kids, Wave, Step), new("sending a child for water", Kids, Point, Step),
        new("stopping up a mouse hole"), new("sewing"), new("winding wool"), new("making the beds"), new("airing the blankets", Stand, Step), new("trimming the rushlights"), new("picking over the lentils", SitGround, Step),
        new("shelling peas on the step", Summer, SitGround, Step), new("plucking a pigeon"), new("stoning plums", Autumn), new("salting beans down for the winter", Autumn),
        new("stirring a pot of soap"), new("grinding spices", Rich), new("telling the maid to do it again", Rich, Point), new("writing a list for the cook", Rich), new("counting how long the flour will last", Poor),
        new("making one egg do for three", Poor), new("doing the lodger's washing", Lodgers), new("putting a stone on the pickle"), new("singing over the washing-up", Cheerful),
        new("sitting down for the first time today"), new("sharing a pot of something with the neighbour", Sociable, Talk, Step), new("telling the neighbour everything", Gossip, Talk, Step),
        new("hearing two children say it was the other", Kids), new("putting nettles to dry", Spring), new("stopping a draught with moss", Winter), new("scratching the pig's back", Pig, Stand, Step));

    public static readonly Pack Cooking = Pack.Steps(
        new("cooking dinner"), new("chopping onions and crying"), new("stirring the pot"), new("tasting and adding salt"), new("turning the bacon"), new("cutting trenchers"));

    public static readonly Pack Suppering = Pack.Steps(
        new("cooking supper"), new("warming what is left of dinner"), new("toasting bread at the fire"), new("ladling out the broth"), new("frying an onion"), new("scraping carrots"));

    public static readonly Pack Serving = Pack.Of(
        new("carrying up wood for the chambers"), new("trimming the lamps"), new("polishing the plate"), new("waiting at table"), new("brushing the master's cloak"), new("holding a door"), new("standing behind a chair"),
        new("running down for wine"), new("announcing somebody and getting the name wrong"), new("strewing the hall with rushes"),
        new("eating what came back from the table"), new("listening at a door", Curious), new("turning the mattresses"), new("emptying the basins"), new("lighting forty candles"), new("being told off by the steward"),
        new("telling off a kitchen boy"), new("yawning behind a hand"), new("sweeping the stairs from the top"), new("carrying a tray up two flights"),
        new("laying out clothes"), new("scouring a cauldron"), new("sweeping the court", Sweep, Step), new("beating a carpet", Hammer, Step), new("gossiping in the pantry", Gossip), new("mending a torn curtain"),
        new("feeding the hounds"), new("asking for an evening off"), new("looking for the lady's other glove"), new("fetching water for a bath"));

    // ---------------------------------------------------------------- under a load

    /// <summary>Where the load is taken up, and where it is set down.</summary>
    private static readonly Dictionary<string, (Pack Up, Pack Down)> Loads = new()
    {
        ["porter"] = (Pack.Steps(new("taking up a load"), new("getting a sack of rye on their shoulder"), new("roping a crate"), new("spitting on their hands"), new("waiting while the factor counts", Talk),
            new("taking the light end this time"), new("lifting a bale of wool"), new("asking what is in it that weighs so much", Talk), new("shouldering a chest of somebody's linen"), new("taking two at once for a bet"),
                                 new("retying a knot"), new("loading a barrow with firkins")),
                      Pack.Steps(new("setting down a load"), new("asking where it should go", Talk), new("wiping their neck"), new("getting a chalk mark for the sack"), new("rubbing a sore shoulder"),
                          new("setting a crate down on their own foot"), new("being given a drink for it", Drink), new("counting what is still to come"), new("sitting on what they carried", SitGround), new("being told it is the wrong door", Talk),
                                 new("resting their back against a wall"), new("being paid, one farthing short", Talk))),
        ["miller's man"] = (Pack.Steps(new("taking up a sack of flour"), new("tying a sack shut"), new("weighing a sack"), new("knocking flour out of their hat"), new("loading the donkey"),
            new("sweeping round the millstones", Sweep), new("shouldering a sack of bran"), new("asking whose corn this is", Talk), new("sneezing"), new("patting the donkey")),
                            Pack.Steps(new("bringing somebody their flour", Talk), new("taking in a sack of corn"), new("arguing that it is the same sack", Talk), new("leaving white footprints"),
                                new("sharing a crust with the donkey", Eat), new("being told the miller is a thief", Talk), new("emptying a sack into a bin"), new("collecting empty sacks"), new("resting on the flour", SitGround),
                                new("shaking out the sacks"))),
        ["digger"] = (Pack.Steps(new("digging a ditch", Sweep), new("throwing out clay", Sweep), new("cutting turf", Sweep), new("leaning on the spade"), new("prising out a stone"), new("digging where the clerk said", Sweep),
            new("finding an old coin", Scrub), new("shoring up the side"), new("baling out the hole"), new("spitting on their hands")),
                      Pack.Steps(new("tipping out a barrow of earth"), new("treading the earth down", Dance), new("filling a hole in the road", Sweep), new("laying stones in the mud", Scrub), new("resting their back", SitGround),
                          new("scraping the spade clean"), new("telling somebody to walk round", Point), new("drinking from a jug", Drink), new("digging where the alderman said", Sweep), new("looking at how little it seems"))),
        ["carter's man"] = (Pack.Steps(new("loading the cart"), new("tying down the load"), new("backing the horse in", Wave), new("greasing a wheel", Rub), new("stacking barrels three high"),
            new("hanging a nosebag on the horse"), new("looking under the cart", Scrub), new("throwing a rope over"), new("counting sacks with the carter", Talk), new("holding the horse's head")),
                            Pack.Steps(new("unloading the cart"), new("handing down crates"), new("asking for a signature", Talk), new("sweeping out the cart", Sweep), new("shouting for somebody to move", Point),
                                new("having a drink on the tailboard", Drink), new("rolling barrels off a plank"), new("carrying what the cart could not reach"), new("mending a strap", SitGround), new("dozing in the shade of the cart", SitGround))),
        ["woodcutter"] = (Pack.Steps(new("splitting logs", Hammer), new("stacking a cord of wood"), new("sharpening the axe", Rub), new("tying up faggots"), new("sawing a trunk", Rub), new("trimming branches", Hammer),
            new("driving in a wedge", Hammer), new("counting rings", Scrub), new("knocking the axe head tight", Hammer), new("taking up a bundle of firewood")),
                          Pack.Steps(new("bringing somebody firewood"), new("stacking wood against a wall"), new("selling a bundle at the door", Talk), new("picking splinters out of their palm"),
                              new("telling somebody it is dry", Talk), new("chopping it smaller for a widow", Hammer), new("eating an onion", Eat), new("brushing off the bark"), new("being asked for bigger logs", Talk),
                              new("resting on a chopping block", SitGround))),
        ["water carrier"] = (Pack.Steps(new("filling the buckets"), new("lifting the yoke"), new("waiting for somebody to finish", Talk), new("fishing out a dropped bucket", Scrub), new("drinking from their hands", Drink),
            new("pouring one bucket into another"), new("tipping out a frog"), new("wringing out a sleeve", Rub), new("rubbing the mark of the yoke"), new("crying fresh water", Talk)),
                             Pack.Steps(new("pouring water into somebody's barrel"), new("crying water, a farthing the pair", Talk), new("being told it is not cold", Talk), new("giving a dog a drink"),
                                 new("setting down the yoke"), new("filling a horse trough"), new("splashing a child who asked for it"), new("counting farthings"), new("stopping a leak with a rag", Scrub),
                                 new("resting on an upturned bucket", SitGround))),
        ["mason's labourer"] = (Pack.Steps(new("mixing mortar", Sweep), new("loading the hod"), new("picking out square stones", Scrub), new("sifting sand", Rub), new("hitching stones to the hoist"),
            new("slaking lime and standing well back"), new("washing the trowels", Scrub), new("carrying water for the mortar"), new("breaking stone for rubble", Hammer), new("shovelling sand", Sweep)),
                                Pack.Steps(new("handing stones up the ladder"), new("filling a gap with rubble"), new("holding the line for the mason"), new("being told more, and wetter", Talk),
                                    new("knocking old mortar off a stone", Hammer), new("scraping the boards", Rub), new("putting up a scaffold pole"), new("whistling up at the scaffold"), new("dropping the hod"),
                                    new("sitting on the wall they are building", SitGround))),
        ["night-soil man"] = (Pack.Steps(new("scouring the cart", Scrub), new("emptying a privy behind the houses", Sweep), new("shovelling out a gutter", Sweep), new("scraping the street clean", Sweep),
            new("tying a cloth over their nose"), new("raking the dung heap", Sweep), new("lifting the full tubs"), new("asking who put a boot down there", Talk), new("hanging the lantern on the cart"), new("strewing lime")),
                              Pack.Steps(new("tipping the tub on the heap"), new("selling dung to a gardener", Talk), new("being given a wide berth"), new("being paid from the end of a stick", Talk),
                                  new("washing at the river stairs", Scrub), new("sluicing out the tubs"), new("raising their hat to nobody's delight", Wave), new("eating well out of the wind", Eat),
                                  new("finding a silver button", Scrub), new("telling a child it is honest work", Talk))),
        ["thatcher's lad"] = (Pack.Steps(new("combing straw"), new("wetting the straw"), new("tying straw into bundles", Scrub), new("splitting hazel for pegs", Hammer), new("carrying the ladder"),
            new("sharpening pegs", SitGround), new("chasing a hen out of the straw", Wave), new("cutting reed"), new("looking for the thatcher's knife", Scrub), new("carrying up a bundle")),
                              Pack.Steps(new("handing bundles up the ladder"), new("holding the ladder"), new("raking off old thatch", Sweep), new("being hit by falling straw"), new("clearing up the old straw", Sweep),
                                  new("being told to stop whistling", Talk), new("beating the eaves level", Hammer), new("picking straw out of their shirt"), new("looking up at the ridge", Point), new("resting on the straw", SitGround)))
    };

    public static (Pack Up, Pack Down) LoadsOf(string trade) => Loads.TryGetValue(trade, out var known) ? known : Loads["porter"];

    // ---------------------------------------------------------------- on the land

    private static readonly Pack Ploughing = Pack.Steps(new("leading the oxen out"), new("walking behind the plough", Sweep), new("breaking clods with a mallet", Hammer), new("picking stones off the furrows", Scrub),
        new("turning the oxen at the headland", Wave), new("scraping mud off the ploughshare", Rub), new("resting the team"), new("spreading dung", Sweep), new("burning weeds"), new("mending the plough strap", SitGround),
        new("setting a straight furrow by a far tree", Point), new("cleaning out the ditch", Sweep));
    private static readonly Pack Sowing = Pack.Steps(new("filling the seed basket"), new("sowing barley, a handful to a step"), new("scaring the crows off the seed", Wave), new("harrowing the seed in", Sweep),
        new("sowing peas between the rows", Scrub), new("setting beans with a stick", Scrub), new("carting dung", Sweep), new("mending the hedge"), new("draining a wet corner", Sweep), new("lending the neighbour a harrow", Talk),
        new("looking at the sky", Point), new("weeding the young corn", Scrub));
    private static readonly Pack Haymaking = Pack.Steps(new("whetting the scythe", Rub), new("mowing in a row with the others", Sweep), new("turning the hay", Sweep), new("raking hay into rows", Sweep), new("building a haycock"),
        new("pitching hay on to the cart", Sweep), new("weeding thistles out of the wheat", Scrub), new("drinking from the stone jug", Drink), new("wiping their face with their sleeve"), new("singing to keep the row together", Cheer),
        new("lifting a nest out of the way", Scrub), new("chasing a hare", Point));
    private static readonly Pack Reaping = Pack.Steps(new("reaping wheat", Sweep), new("binding sheaves", Scrub), new("setting sheaves up in stooks"), new("sharpening the sickle", Rub), new("carting the sheaves home", Sweep),
        new("gleaning what fell", Scrub), new("counting the tithe sheaves", Talk), new("racing the next strip", Sweep), new("drinking in the shade of a stook", SitGround), new("straightening up with a hand on their back"),
        new("chasing gleaners off too soon", Wave), new("plaiting the last sheaf into a doll", SitGround));
    private static readonly Pack Wintering = Pack.Steps(new("threshing in the barn", Hammer), new("winnowing corn"), new("laying a hedge", Hammer), new("mending hurdles", Hammer), new("spreading marl", Sweep),
        new("feeding turnips to the sheep"), new("cutting ice off the trough", Hammer), new("carrying hay to the beasts"), new("splitting posts", Hammer), new("sorting seed for the spring"), new("cleaning out the byre", Sweep),
        new("setting a trap for a fox", Scrub));
    private static readonly Pack Vines = Pack.Steps(new("pruning the vines"), new("tying vines to the poles"), new("hoeing between the rows", Sweep), new("pinching out shoots"), new("setting new poles", Hammer),
        new("propping up a broken wall"), new("tasting a grape too early", Eat), new("chasing starlings", Wave), new("sharpening the pruning hook", Rub), new("looking for mildew"), new("carrying earth back up the slope"),
        new("talking about the last good year", Talk));
    private static readonly Pack Orchard = Pack.Steps(new("cutting out dead wood"), new("propping a heavy branch"), new("scraping moss off a trunk", Rub), new("grafting a pear on a quince"), new("scything round the trees", Sweep),
        new("picking up windfalls", Scrub), new("moving the ladder"), new("driving out a goat", Wave), new("whitewashing the trunks"), new("looking at the blossom and the sky", Point), new("filling a basket"),
        new("eating what they should be picking", Eat));
    private static readonly Pack Beds = Pack.Steps(new("digging over a bed", Sweep), new("setting out cabbages", Scrub), new("weeding onions", Scrub), new("hoeing", Sweep), new("carrying water to the rows"), new("tying up peas"),
        new("picking slugs off the lettuce", Scrub), new("pulling leeks for the market", Scrub), new("spreading dung", Sweep), new("mending the wattle fence"), new("chasing a hen off the seed", Wave), new("sowing carrots", Scrub));
    private static readonly Pack Grazing = Pack.Steps(new("counting the cows"), new("mowing a strip for the calves", Sweep), new("mending a gap in the fence", Hammer), new("pulling a calf out of the ditch", Rub),
        new("looking at a lame cow's foot"), new("moving the beasts to fresh grass", Wave), new("cutting back brambles", Sweep), new("filling the trough"), new("whittling a stick", SitGround), new("raking up", Sweep),
        new("scything nettles", Sweep), new("watching the herd", SitGround));
    /// <summary>For those whose strip is too far to be back by night.</summary>
    public static readonly Pack Yard = Pack.Of(new("mending a hurdle", Hammer, Step), new("sharpening the scythe", Rub, Step), new("greasing the cart", Rub, Step), new("sorting seed"), new("feeding the ox"),
        new("cleaning out the byre", Sweep, Step), new("plaiting a straw rope", SitGround, Step), new("carving pegs", SitGround, Step), new("putting a new handle on a fork", Hammer, Step), new("mending harness", SitGround, Step),
        new("turning the dung heap", Sweep, Step), new("stacking turves", Stand, Step), new("cutting chaff", Hammer, Step),
        new("looking at a cow that will not eat"), new("threshing a few sheaves", Hammer, Step), new("patching the byre roof"), new("setting snares behind the barn"), new("asking a neighbour for the loan of his ox", Talk, Step));

    /// <param name="season">0 spring .. 3 winter, or -1 where there is none to speak of.</param>
    public static Pack OnTheLand(string field, int season) => field switch
    {
        "the vineyard" => Vines, "the orchard" => Orchard, "the garden" => Beds, "the meadow" => season == 1 ? Haymaking : Grazing,
        _ => season switch { 0 => Sowing, 1 => Haymaking, 2 => Reaping, 3 => Wintering, _ => Ploughing }
    };

    // ---------------------------------------------------------------- the old, the great and the learned

    /// <summary>On a bench, and so nothing for which one has to stand up.</summary>
    public static readonly Pack OnTheBench = Pack.Of(
        new("sitting in the sun", Sit), new("watching the world go by", Sit), new("feeding crumbs to the sparrows", Sit), new("nodding off over their stick", Sit), new("telling whoever sits there how it used to be", Sit),
        new("grumbling about carts these days", Sit), new("counting who goes into the inn", Sit), new("rubbing a bad knee", Sit), new("being asked the way and enjoying it", Sit),
        new("keeping an eye on other people's children", Sit), new("remembering a dance", Sit), new("arguing about a flood before anybody was born", Sit), new("eating a soft bun", Sit), new("listening to the bells", Sit),
        new("foretelling the weather by a toe", Sit), new("waving to a neighbour who does not see it", Sit), new("humming", Sit), new("thinking of nothing at all", Sit));

    public static readonly Pack Grey = Pack.Of(
        new("dozing by the fire"), new("winding wool for whoever needs it"), new("minding the pot"), new("telling a child about the great snow"), new("shelling beans"), new("looking for the stick that is in their hand"),
        new("saying the rosary"), new("sorting buttons"), new("mending a net from memory"), new("stretching their legs", Stand, Step), new("sweeping the step, a little at a time", Sweep, Step),
        new("standing at the gate to see who comes by", Stand, Step), new("feeding the hens", Hens, Stand, Step), new("talking to somebody long dead"), new("warming their feet"), new("taking a spoon of syrup for the cough"),
        new("telling everybody how to do it"), new("being read to"), new("plaiting onions"), new("oiling an old sword", Man), new("knitting a stocking", Woman), new("teaching a child to count on beans"),
        new("letting the cat sleep on them", Cat), new("asking what day it is"), new("telling how it used to be", Talk, Step), new("rubbing their knees with nettles"), new("putting their affairs in order"),
        new("peeling an apple in one piece", Autumn), new("falling asleep in the middle of a story"), new("sitting where the draught is not"));

    public static readonly Pack Pilgrim = Pack.Of(
        new("soaking blistered feet"), new("patching a boot"), new("asking how far it is to the shrine", Talk, Step), new("showing a lead badge from the last shrine", Talk, Step), new("telling of the mountains"),
        new("praying for whoever paid their supper"), new("washing their only shirt"), new("drying a cloak by the fire"), new("counting the days left", Any), new("begging a night more of the innkeeper"),
        new("carving a cross into their staff", SitGround, Step), new("singing a road song"), new("selling a splinter of something holy"), new("writing down a promise"), new("asking to have a letter read"), new("resting on the way"));

    public static readonly Pack Leisure = Pack.Of(
        new("being dressed by two people"), new("hearing a chaplain read"), new("trying on a new gown", Woman), new("feeding a falcon", Man), new("a game of chess by the window"), new("dictating a letter to a cousin at court"),
        new("listening to a man who wants money"), new("walking in the garden"), new("having their portrait begun"), new("looking over the steward's accounts"), new("playing a tune on the lute"),
        new("embroidering a glove", Woman), new("trying a horse in the yard", Man), new("scolding a page"), new("reading a romance"), new("receiving guests"), new("being bored"), new("choosing a wine for supper"),
        new("talking of a marriage"), new("sitting for an hour with the priest"), new("playing with a small dog"), new("fencing with the captain", Man), new("counting the guests for the feast"), new("looking out at the rain that is not there"));

    public static readonly Pack Promenade = Pack.Of(
        new("taking a turn about the town", Talk), new("looking at the stalls and buying nothing"), new("nodding to those who bow", Wave), new("asking a craftsman his price", Talk), new("stopping to be seen"),
        new("speaking with a friend of the family", Talk), new("pointing out where the old wall stood", Point), new("complaining of the smell", Talk), new("admiring a hat"));

    public static readonly Pack Student = Pack.Of(
        new("at lectures"), new("copying a page of Aristotle"), new("sharpening a pen"), new("learning a list of kings by heart"), new("over a book"), new("asleep over a book", Late), new("borrowing ink"),
        new("arguing that nothing can be proved"), new("writing home for money"), new("translating the same line again"), new("being asked a question and not knowing"), new("sharing one candle between three"),
        new("mending the elbow of a gown"), new("drawing the master with donkey's ears"), new("drinking somebody else's beer", Thirsty), new("memorising the bones of the hand"), new("singing in Latin"),
        new("eating bread over the parchment"), new("counting the days till the vacation"));

    public static readonly Pack Master = Pack.Of(
        new("reading aloud from the great book"), new("asking a question that nobody answers"), new("correcting verses"), new("looking for their spectacles"), new("writing a letter to a scholar abroad"), new("over a book"),
        new("explaining the planets with an apple"), new("disputing with a colleague"), new("having a pen cut for them"), new("turning down a bad argument"), new("dozing behind a folio"),
        new("adding a note in the margin"), new("examining a boy from the country"), new("complaining about the wine in the hall"), new("chaining the books up again"));

    public static readonly Pack Singer = Pack.Of(
        new("sleeping till the sun is high"), new("putting a new string on the lute"), new("looking for a rhyme"), new("learning a song from a carter"), new("trying a tune under their breath"), new("washing the good shirt"),
        new("asking the innkeeper to wait for the money"), new("eating a late breakfast"), new("writing a rude verse about a baron"), new("teaching the potboy a chorus"), new("counting the pennies in the hat"),
        new("resting their voice"), new("mending a bell on their sleeve"), new("telling a maid she is in the song"));

    public static readonly Pack Performing = Pack.Of(
        new("singing for pennies"), new("singing the one about the drowned bell"), new("passing the hat round", Beg), new("playing a jig"), new("bowing to six people", Wave), new("being asked for the one with the goose", Talk),
        new("tuning a string"), new("singing louder than the fishwives"), new("singing a long ballad about a short war"));

    public static readonly Pack AtTheInnSinging = Pack.Of(
        new("singing at the inn"), new("playing for the dancers"), new("being bought a drink"), new("singing the sad one"), new("singing the one everybody knows"), new("making up a verse about the innkeeper"),
        new("drinking between two songs"), new("singing the last song, and then one more"));

    // ---------------------------------------------------------------- those who serve God

    public static readonly Pack Priest = Pack.Of(
        new("at prayer", Kneel), new("reading the office"), new("writing Sunday's sermon"), new("crossing out Sunday's sermon"), new("hearing confessions"), new("counting candle ends"), new("washing the chalice"),
        new("writing a baptism into the book"), new("talking a couple through their vows"), new("asking the sexton about the roof"), new("giving bread to somebody at the door", Talk, Step),
        new("weeding round the graves", Scrub, Grave), new("blessing a new cart", Talk, Step), new("saying mass for the dead", Kneel), new("teaching a boy to ring the bell"), new("settling a quarrel over a hen", Talk, Step),
        new("reading a letter for a widow"), new("looking for mice in the vestments"), new("trimming the altar lamp"), new("walking the churchyard with a book", Stand, Step), new("sitting with the parish accounts"));

    public static readonly Pack Sexton = Pack.Of(
        new("ringing the bell"), new("sweeping the porch", Sweep, Step), new("digging a grave", Sweep, Grave), new("filling the lamps"), new("chasing pigeons out of the nave"), new("oiling the bell rope's wheel"),
        new("sweeping the nave"), new("scraping wax off the floor"), new("locking the poor box"), new("weeding between the graves", Scrub, Grave), new("putting out the benches for the old"), new("mending a cracked pane"),
        new("winding the clock"), new("driving dogs out of the churchyard", Wave, Step), new("polishing the candlesticks"), new("filling the holy water"), new("telling a child to get down off the wall", Point, Step),
        new("sleeping behind the organ loft"), new("putting a slate back"), new("carrying the cross indoors"));

    public static readonly Pack Monk = Pack.Of(
        new("copying a psalm in the scriptorium"), new("painting a snail in the margin"), new("ruling lines on parchment"), new("weeding the physic garden"), new("straining honey"), new("tending the sick brothers"),
        new("listening to the reading at table"), new("washing dishes for the good of their soul"), new("binding a book"), new("tending the carp pond"), new("scrubbing the refectory"), new("brewing for the house"),
        new("teaching a novice to chant"), new("mending a sandal"), new("counting the guests' blankets"), new("silent, for the hour of silence"), new("pressing cheeses"), new("confessing a cross thought"),
        new("grinding blue for the painter"), new("copying the same psalm once more"));

    /// <summary>The hours of the day, as a house of religion keeps them.</summary>
    public static readonly Pack Offices = Pack.Steps(new("singing the office", Kneel), new("at prayer in the choir", Kneel), new("chanting psalms", Kneel), new("listening to a reading from the Rule", Kneel),
        new("kneeling in silence", Kneel), new("singing vespers", Kneel));

    // ---------------------------------------------------------------- on watch

    public static readonly Pack AtTheGate = Pack.Of(
        new("keeping the gate", Guard), new("looking under the load of a cart", Talk), new("asking a pedlar his business", Talk), new("taking the toll for a cow", Talk),
        new("leaning on the wall when the sergeant is not looking", Guard), new("counting carts", Guard), new("sending a beggar round the other way", Point), new("telling a farmer where the market is", Point), new("yawning into a glove", Guard),
        new("stamping their feet", Guard), new("hearing news from the road", Talk), new("standing straight for a lady's litter", Guard), new("waving a carter through", Wave), new("letting a child touch the shield", Guard),
        new("eating a heel of bread on duty", Guard), new("arguing about whose turn it is to stand in the sun", Talk));

    public static readonly Pack AtNight = Pack.Of(
        new("on the night watch", Guard), new("listening to something in the dark", Guard), new("telling somebody the gate is shut till morning", Talk), new("blowing on their fingers", Guard), new("counting the bells", Guard),
        new("telling ghost stories to keep awake", Talk), new("calling the hour", Guard), new("watching the stars go round", Guard), new("standing very still, in case it is the sergeant", Guard), new("waiting for the light", Guard));

    public static readonly Pack InGaol = Pack.Of(
        new("scratching a line in the wall", Rub), new("asking what hour it is", Talk), new("eating bread that a mouse was at first", Eat), new("being told off by the sergeant"), new("singing to annoy the guard", Sing),
        new("saying it was a mistake", Talk), new("looking at a very small window"), new("making a friend of a rat", SitGround));

    public static readonly Pack Rounds = Pack.Of(
        new("on the watch", Guard), new("looking down an alley", Guard), new("listening to a quarrel and letting it be", Guard), new("standing where they can be seen", Guard), new("counting the beggars", Guard),
        new("looking at the stalls", Guard), new("keeping two dogs apart", Wave), new("having a cart moved that is in the way", Point),
        new("being told about a stolen hen", Talk), new("asking a stranger his name", Talk), new("sniffing for smoke", Guard), new("standing in a doorway out of the wind", Guard), new("looking into the well", Guard),
        new("saying good day to everybody", Guard), new("showing a pilgrim the way", Point), new("reading a notice, slowly", Guard),
        new("being given a hot pie", Eat), new("telling a boy to get off that wall", Point), new("looking under a carter's sacks", Guard), new("asking a pedlar for his licence", Talk), new("stepping round a puddle", Guard),
        new("walking a lost child to its door", Talk), new("counting how many steps it is from the gate", Guard), new("taking a stone out of a boot", Guard),
        new("standing aside for a funeral", Guard), new("weighing a loaf that somebody complains of", Guard), new("listening to an old man who was a soldier once", Talk), new("waving to somebody at a window", Wave));

    public static readonly Pack DarkRounds = Pack.Of(
        new("on the night watch", Guard), new("trying the latch of a shop", Guard), new("looking at the moon over the roofs", Point), new("waiting for a drunk to find his door", Guard), new("sending boys home", Point),
        new("calling the hour", Guard), new("sniffing for smoke", Guard), new("looking down an alley", Guard),
        new("listening at a corner", Guard), new("knocking at a house with too much light in it", Guard), new("asking who goes there", Guard), new("being answered by a cat", Guard), new("turning a drinker out of a doorway", Talk),
        new("trimming the lantern", Guard), new("blowing on their fingers", Guard), new("whistling, and stopping", Guard),
        new("counting the windows still lit", Guard), new("standing very still for a while", Guard), new("picking up a hat from the gutter", Scrub), new("telling a fiddler that it is late", Talk));

    public static readonly Pack OffDuty = Pack.Of(
        new("polishing a helmet"), new("scouring rust off the mail with sand"), new("sharpening a spear"), new("telling the family about it"), new("soaking their feet"), new("sleeping in a chair"),
        new("mending the strap of a shield"), new("dicing for tomorrow's early turn"), new("eating whatever is in the pot"), new("being asked to mend the roof"), new("chopping wood", Hammer, Step),
        new("showing a son how to stand", Kids, Guard, Step), new("sitting on the step in their shirt", SitGround, Step), new("complaining about the sergeant"));

    // ---------------------------------------------------------------- on the street

    public static readonly Pack Begging = Pack.Of(
        new("begging", Beg), new("blessing whoever gives", Beg), new("showing a bad leg", Beg), new("telling a sad story", Beg), new("telling another sad story", Beg), new("counting three farthings", Beg),
        new("begging for the love of God", Beg), new("watching feet go by", Beg), new("coughing when somebody rich comes", Beg), new("holding out the bowl", Beg), new("being given half a pie", Beg),
        new("being looked through", Beg), new("singing a hymn with a cracked voice", Beg), new("asking a lady for a penny", Beg));

    public static readonly Pack Drifting = Pack.Of(
        new("sitting against a wall", SitGround), new("eating a crust", SitGround), new("picking lice out of a shirt", SitGround), new("sleeping in the sun", SitGround), new("sorting through a heap of rags", SitGround),
        new("sharing a jug with another beggar", SitGround), new("tying rags round their feet", SitGround), new("talking to a dog", SitGround), new("resting their legs", SitGround), new("looking what the market threw away", Scrub));

    public static readonly Pack Bedless = Pack.Of(
        new("waking up stiff", SitGround), new("shaking the straw out of their rags"), new("washing at a puddle", Scrub), new("asking for yesterday's bread", Beg), new("rolling up their bed"),
        new("looking for the other shoe", SitGround), new("scratching", SitGround), new("saying good morning to a rat", SitGround));

    public static readonly Pack Nightfall = Pack.Of(
        new("looking for a dry corner"), new("stuffing straw under their coat", SitGround), new("eating the last of the crust", SitGround), new("counting the day's farthings twice", SitGround),
        new("saying a prayer for a mild night", Kneel), new("hiding their bowl under a stone", Scrub));

    public static readonly Pack Prowling = Pack.Of(
        new("looking at nothing in particular"), new("counting who has a fat purse"), new("bumping into somebody and begging pardon", Talk), new("leaning where they can see both ways"),
        new("asking the price of something dear", Talk), new("following a merchant with their eyes"), new("walking off before the watch comes round"), new("seeing how a lock is made"), new("whistling, rather too well"),
        new("watching a stall whose keeper looks away"),
        new("having a word with somebody who does not look round", Talk), new("tying a shoe beside a basket", Scrub));

    public static readonly Pack LyingLow = Pack.Of(
        new("sleeping while others work"), new("counting what is under the floorboard"), new("sharpening a small knife"), new("melting down a spoon"), new("practising on a bell purse"),
        new("telling the neighbour they are looking for work"), new("eating well, for once"), new("mending a dark hood"), new("listening on the stairs"), new("playing dice against themselves"),
        new("trying keys in their own door"), new("telling the family a story about where it came from"),
        new("burying something"), new("cutting the marks out of a stolen shirt"));

    public static readonly Pack Sore = Pack.Of(
        new("nursing their pride"), new("picking egg out of their hair"), new("swearing never again"), new("having vinegar put on a bruise"), new("telling it as if it had been somebody else"), new("not going to the window"),
        new("lying on their good side"), new("planning it better"));

    public static readonly Pack AtDoors = Pack.Of(new("trying doors"), new("listening at a shutter"), new("waiting for a light to go out"), new("standing still while the watch goes by"), new("feeling along a window sill"));
}
