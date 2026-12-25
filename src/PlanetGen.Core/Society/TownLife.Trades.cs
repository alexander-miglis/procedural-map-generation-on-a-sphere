using static PlanetGen.Core.Society.Doing;
using static PlanetGen.Core.Society.Where;

namespace PlanetGen.Core.Society;

/// <summary>The work of one trade, stage by stage, and what is carried to a customer when it is done.</summary>
internal sealed class Trade(string brings, Where to, params Bit[] steps)
{
    public readonly Pack Steps = Pack.Steps(steps);
    public readonly Pack Brings = Pack.Of(new Bit(brings, Carry, to));

    // ---------------------------------------------------------------- at a bench

    private static readonly Dictionary<string, Trade> Benches = new()
    {
        ["weaver"] = new("carrying a length of cloth to the tailor", Call,
            new("winding bobbins for the day"), new("counting the threads of the warp"), new("throwing the shuttle", Rub), new("looking for a broken thread"), new("beating the weft home", Rub), new("tying in a new colour"),
            new("weaving to a slow tune", Rub), new("greasing the loom with a candle end", Rub),
            new("measuring a length against their arm"), new("weaving the selvedge tight", Rub), new("picking out a fault with a needle"), new("telling a merchant it is the light and not the wool", Talk),
            new("cutting a finished piece off the loom"), new("folding cloth for the fuller")),
        ["cobbler"] = new("bringing somebody their mended shoes", Call,
            new("drawing round a foot with chalk", SitGround), new("cutting a sole", SitGround), new("waxing a thread", SitGround), new("punching holes with an awl", SitGround), new("stitching an upper", SitGround),
            new("holding a row of pegs between their lips", SitGround), new("hammering a sole flat", Hammer), new("pegging a heel", Hammer),
            new("turning a shoe the right way out", SitGround), new("rubbing tallow into a seam", Rub), new("telling somebody their feet are not the same", Talk), new("patching a boot for the third time", SitGround),
            new("looking for the other clog"), new("hanging finished shoes on the line")),
        ["cooper"] = new("rolling a cask to the brewery", Brewery,
            new("choosing staves"), new("shaving the staves hollow", Rub), new("raising the cask inside a hoop"), new("lighting a fire in the cask to bend it"), new("hauling the staves together with a rope", Rub),
            new("driving the hoops down", Hammer), new("cutting the groove for the head", Rub), new("fitting the head with a rush in the joint", Hammer),
            new("boring the bunghole", Rub), new("filling a cask to see if it leaks"), new("knocking a leak shut", Hammer), new("burning their mark into the lid"), new("splitting hazel for small hoops", Hammer),
            new("putting a new bottom in a bucket", Hammer), new("sweeping up the shavings", Sweep)),
        ["tailor"] = new("carrying a finished coat to its owner", Call,
            new("measuring a customer with a strip of parchment", Talk), new("chalking out a sleeve", SitGround), new("cutting cloth and holding their breath"), new("threading a needle, at the third try", SitGround),
            new("tacking the pieces together", SitGround), new("sewing a long seam", SitGround), new("setting in a sleeve", SitGround), new("ripping out what they sewed yesterday", SitGround),
            new("pressing a seam with a hot iron", Rub), new("making buttonholes", SitGround), new("telling a customer he has not grown fatter", Talk), new("letting out a gown", SitGround),
            new("looking for a dropped needle", Scrub), new("sorting scraps for a patchwork")),
        ["potter"] = new("carrying a basket of jugs to a customer", Call,
            new("treading the clay", Dance), new("picking stones out of the clay", Scrub), new("kneading a lump of clay", Rub), new("throwing jugs on the wheel", SitGround), new("throwing one bowl after another", SitGround),
            new("putting handles on yesterday's jugs"), new("scratching a pattern with a comb"), new("setting pots out to dry", Scrub),
            new("mixing the glaze"), new("dipping pots in the glaze"), new("stacking the kiln"), new("feeding the kiln with brushwood"), new("listening for cracks in the kiln"), new("tapping each pot to hear if it is whole"),
            new("throwing out what broke")),
        ["carpenter"] = new("carrying a door to where it belongs", Call,
            new("picking through the timber"), new("snapping a chalk line"), new("sawing a beam", Rub), new("planing a board", Rub), new("cutting a mortise", Hammer), new("driving a peg home", Hammer),
            new("trying one piece against another"), new("sharpening the plane iron", Rub),
            new("measuring twice"), new("shaving a tenon", Rub), new("nailing up a bench", Hammer), new("squinting along an edge"), new("telling somebody what oak costs", Talk), new("pulling out old nails", Rub),
            new("sweeping up the sawdust", Sweep)),
        ["saddler"] = new("carrying a saddle to the stables", Stables,
            new("soaking leather in the trough"), new("cutting a girth strap"), new("stretching hide over the saddle tree", Rub), new("hammering in brass nails", Hammer), new("stuffing a pad with horsehair"),
            new("stitching a bridle", SitGround), new("waxing the thread", SitGround), new("oiling old harness", Rub),
            new("punching holes in a stirrup leather", Hammer), new("measuring a carter's horse"), new("mending a collar that chafes", SitGround), new("polishing a buckle", Rub), new("smelling a hide before buying it"),
            new("telling a rider it is the horse and not the saddle", Talk)),
        ["candlemaker"] = new("carrying candles to the church", Church,
            new("cutting wicks to length"), new("chopping suet", Hammer), new("melting tallow over a slow fire"), new("skimming the kettle"), new("dipping the first row of candles"),
            new("dipping the second row while the first one hardens"), new("hanging dipped candles on the rack"), new("rolling a wax candle for the altar", Rub),
            new("trimming the ends"), new("tying candles in dozens"), new("opening every window because of the smell"), new("scraping up spilt tallow", Scrub), new("weighing beeswax"), new("swearing there is no mutton fat in it", Talk)),
        ["tanner"] = new("carrying a finished hide to the saddler", Call,
            new("scraping the hair off a hide", Rub), new("hauling skins out of the lime"), new("treading hides in the vat", Dance), new("grinding oak bark", Rub), new("turning the hides in the pit"),
            new("stirring what nobody wants to smell"), new("rinsing a skin and rinsing it again"), new("stretching a hide on the frame", Rub),
            new("working oil into the leather", Rub), new("shaving a skin thin", Rub), new("sniffing their sleeve and shrugging"), new("being asked to stand downwind", Talk), new("beating a hide soft", Hammer),
            new("counting skins with a butcher", Talk)),
        ["ropemaker"] = new("carrying a coil of rope to a customer", Call,
            new("combing hemp", Rub), new("tying hemp round their waist"), new("spinning yarn, walking backwards"), new("hooking the yarns to the wheel"), new("twisting three strands into one", Rub), new("tarring a cable", Rub),
            new("pulling a rope to see if it holds", Rub), new("coiling a finished rope"),
            new("splicing an eye", SitGround), new("shouting at whoever stepped on the line", Point), new("whipping the ends with twine", SitGround), new("measuring out a bell rope"),
            new("picking the knots out of old rope", SitGround), new("haggling over a halter", Talk)),
        ["glover"] = new("bringing a pair of gloves to a customer", Call,
            new("softening a kidskin over the stake", Rub), new("tracing a hand"), new("cutting out thumbs", SitGround), new("sewing a finger with small stitches", SitGround), new("sewing the next finger", SitGround),
            new("turning a glove with a stick", SitGround), new("rubbing chalk into white leather", Rub), new("lining a pair with rabbit", SitGround),
            new("stitching a cuff in red silk", SitGround), new("matching a left to a right"), new("trying a glove on a lady's hand", Talk), new("laying gloves under a weight"), new("patching a falconer's gauntlet", SitGround),
            new("counting thumbs")),
        ["wheelwright"] = new("rolling a wheel to a waiting cart", Stables,
            new("turning the hub", Rub), new("boring the hub", Rub), new("shaving spokes", Rub), new("driving spokes into the hub", Hammer), new("sawing the rim pieces", Rub), new("pegging the rim together", Hammer),
            new("spinning a wheel to see if it runs true"), new("calling the smith about an iron tyre", Talk),
            new("pouring water on a hot tyre"), new("greasing an axle", Rub), new("looking under somebody's cart", Scrub), new("knocking out a broken spoke", Hammer), new("choosing elm for a hub"),
            new("telling a carter it will not last till harvest", Talk)),
        ["basket maker"] = new("carrying baskets to a customer", Call,
            new("sorting willow by length", SitGround), new("soaking the rods"), new("stripping bark from a rod", SitGround), new("laying the base of a basket", SitGround), new("weaving the sides up", SitGround),
            new("bending a handle", SitGround), new("finishing the rim", SitGround), new("trimming the ends with a knife", SitGround),
            new("making an eel trap", SitGround), new("sitting in a basket to prove it is strong", SitGround), new("weaving a cradle", SitGround), new("mending the bottom of a creel", SitGround), new("stacking baskets by size"),
            new("selling a basket with a hole for half", Talk)),
        ["dyer"] = new("carrying dyed cloth back to the weaver", Call,
            new("crushing madder roots", Hammer), new("stirring the blue vat"), new("lifting the cloth to see the colour turn"), new("wringing out a red length", Rub), new("hanging wet cloth on the poles"),
            new("fetching water for the vats"), new("throwing alum into the pot"), new("washing their blue hands, for nothing", Rub),
            new("comparing two reds in the light"), new("boiling onion skins for yellow"), new("telling a customer that green is green", Talk), new("rinsing cloth till the water runs clear", Scrub),
            new("adding a bucket of what is better not asked about"), new("folding what has dried")),
        ["hatter"] = new("carrying a hat box to a customer", Call,
            new("carding fur for felt", Rub), new("steaming the felt"), new("beating the felt", Hammer), new("pulling a hood over the block", Rub), new("cutting a brim"), new("brushing the nap", Rub),
            new("sewing in a band", SitGround), new("dyeing a batch black"),
            new("sticking a feather in a hat"), new("trying it on themselves"), new("telling a customer it suits him", Talk), new("stiffening a brim with glue"), new("measuring a head with a string", Talk), new("airing last year's hats")),
        ["turner"] = new("carrying a set of bowls to the inn", Tavern,
            new("splitting a log into blanks", Hammer), new("setting a blank in the lathe"), new("treading the lathe", Rub), new("hollowing a bowl", Rub), new("turning a chair leg", Rub),
            new("turning three more just like it", Rub), new("sharpening a gouge", Rub), new("rubbing a bowl with beeswax", Rub),
            new("throwing a cracked bowl on the fire"), new("turning a spinning top for a child", Rub), new("fitting a new cord to the lathe"), new("shaking the chips out of their hair"), new("counting plates into dozens"),
            new("feeling a rim for splinters")),
        ["tinker"] = new("bringing somebody their mended kettle", Call,
            new("calling for pots to mend", Talk), new("beating a dent out of a pan", Hammer), new("patching a kettle", Hammer), new("melting solder"), new("riveting a handle", Hammer), new("scouring a black pan", Rub),
            new("holding a pot up to the light"), new("cutting a patch from an older pot"),
            new("sharpening a pair of shears", Rub), new("telling news from three towns away", Talk), new("mending a lantern", SitGround), new("bargaining for a broken ladle", Talk), new("blowing up the little brazier", Scrub),
            new("trying whether it holds water")),
        ["bowyer"] = new("bringing a bow to an archer", Call,
            new("choosing a stave of yew"), new("following the grain with a drawknife", Rub), new("scraping a limb thin", Rub), new("bending a stave over the knee", Rub), new("tillering a bow on the wall"),
            new("cutting the nocks", SitGround), new("twisting a bowstring", SitGround), new("waxing a string", SitGround),
            new("shooting a new bow in", Shoot), new("binding the grip with leather", SitGround), new("fletching a sheaf of arrows", SitGround), new("straightening shafts over steam"), new("oiling finished bows", Rub),
            new("telling a young man it is too strong for him", Talk)),
        ["joiner"] = new("carrying a stool to a customer", Call,
            new("marking out a panel"), new("planing the edge of a board", Rub), new("cutting a dovetail", Rub), new("trying a joint that almost fits"), new("boiling the glue"), new("clamping a chest together", Rub),
            new("tapping a panel into its frame", Hammer), new("carving a rose on a lid", Hammer),
            new("hanging the door of a cupboard"), new("scraping off dried glue", Rub), new("fitting a drawer that sticks", Rub), new("rubbing oil into walnut", Rub), new("mending a widow's chair for nothing", Hammer),
            new("sweeping up curls of wood", Sweep)),
        ["locksmith"] = new("bringing somebody a new key", Call,
            new("filing a key", Rub), new("filing it a little more", Rub), new("trying a key in the lock"), new("cutting a ward plate"), new("bending a spring"), new("hammering out a hasp", Hammer),
            new("greasing a rusty bolt", Rub), new("taking an old lock apart", SitGround),
            new("looking for the screw that rolled away", Scrub), new("opening a chest whose key is lost"), new("being asked not to tell how", Talk), new("putting a lock together again", SitGround),
            new("riveting a lock plate to a chest", Hammer), new("sorting a box of old keys", SitGround)),

        // ---- what women do for money
        ["seamstress"] = new("bringing a mended gown to its owner", Call,
            new("sorting what is to be mended", SitGround), new("hemming sheets", SitGround), new("sewing shirts for a merchant", SitGround), new("turning a collar", SitGround), new("darning by the light of the door", SitGround),
            new("unpicking an old gown for its cloth", SitGround), new("pinning a hem on a customer", Scrub), new("biting off a thread", SitGround),
            new("letting out a bodice", SitGround), new("ironing smooth what was sewn", Rub), new("sewing on a patch that shows", SitGround), new("sewing a christening gown", SitGround), new("looking for the pin with their foot"),
            new("being paid in eggs", Talk)),
        ["spinner"] = new("carrying yarn to the weaver", Call,
            new("picking burrs out of a fleece", SitGround), new("carding wool", Rub), new("filling the distaff", SitGround), new("spinning", SitGround), new("spinning and talking", Talk),
            new("winding yarn off the spindle", SitGround), new("joining a broken thread", SitGround), new("spinning fine for a lady", SitGround),
            new("spinning coarse for sacks", SitGround), new("winding yarn round a child's hands", SitGround), new("weighing the day's yarn"), new("hearing that wool is dearer again", Talk),
            new("greasing the wool with butter", Rub), new("washing a fleece", Scrub)),
        ["laundress"] = new("carrying clean linen to its owner", Call,
            new("sorting other people's linen", SitGround), new("soaking shirts in lye"), new("scrubbing collars", Scrub), new("beating sheets with a paddle", Hammer), new("rinsing", Scrub),
            new("wringing a sheet with a neighbour", Rub), new("hanging out the wash"), new("chasing a shirt down the street", Point),
            new("taking the wash in"), new("folding sheets corner to corner"), new("rubbing out a wine stain", Scrub), new("wondering how anybody got this so dirty"), new("boiling a cauldron of whites"),
            new("smoothing linen with a glass stone", Rub)),
        ["brewster"] = new("carrying a jug of new ale to a customer", Call,
            new("turning the malt", Sweep), new("grinding malt", Rub), new("heating water for the mash"), new("stirring the mash"), new("straining the wort"), new("throwing in bog myrtle"), new("skimming off the yeast"),
            new("tasting, to be sure", Drink),
            new("tasting again", Drink), new("putting the ale pole out over the door"), new("filling a neighbour's jug", Talk), new("scrubbing out a tub", Scrub), new("arguing with the ale taster", Talk), new("chalking up who owes for what")),
        ["lacemaker"] = new("bringing a collar of lace to a lady", Call,
            new("pricking out a pattern", SitGround), new("winding the bobbins", SitGround), new("setting the pins", SitGround), new("crossing and twisting", SitGround), new("counting under their breath", SitGround),
            new("undoing an hour's work", SitGround), new("resting their eyes", SitGround), new("making a rose out of thread", SitGround),
            new("washing their hands before touching it", Rub), new("moving the pillow into the light", SitGround), new("pinning up a finished edge"), new("showing lace to somebody's maid", Talk),
            new("starting on a second cuff", SitGround), new("teaching a niece the easy stitch", SitGround)),
        ["midwife"] = new("bringing a caudle to a new mother", Call,
            new("boiling linen"), new("drying raspberry leaves", SitGround), new("telling a young wife what to eat", Talk), new("feeling which way the child lies"), new("sitting with a woman whose time has come"),
            new("sending the husband out", Point), new("washing a newborn child"), new("telling the grandmother it has her nose", Talk),
            new("grinding fennel seed", Rub), new("cutting swaddling bands"), new("telling a father he may come in", Talk), new("looking in on a child of last week"), new("sleeping sitting up", SitGround),
            new("packing the bag again, just in case", SitGround)),
        ["herbalist"] = new("bringing a sick neighbour a draught", Call,
            new("hanging sage up to dry"), new("pounding roots in a mortar", Rub), new("straining a syrup"), new("boiling willow bark for a fever"), new("looking at somebody's tongue", Talk),
            new("mixing a salve with goose fat", Rub), new("pulling up mint by the wall", Scrub), new("tying lavender in bunches", SitGround),
            new("smelling a jar and throwing it out"), new("telling somebody it will pass", Talk), new("writing a cross on the lid of the henbane"), new("putting leeches back in the pot"),
            new("sorting seeds into twists of cloth", SitGround), new("telling an old man to drink less", Talk)),
        ["embroiderer"] = new("bringing an altar cloth to the church", Church,
            new("stretching linen on the frame"), new("drawing a lily in charcoal", SitGround), new("couching down gold thread", SitGround), new("filling in a leaf in green", SitGround), new("sorting silks by colour", SitGround),
            new("threading ten needles", SitGround), new("giving a saint a face", SitGround), new("giving the saint a better face", SitGround),
            new("stitching a border of vines", SitGround), new("holding it out at arm's length"), new("snipping threads at the back", SitGround), new("showing the priest how far it is", Talk),
            new("sewing pearls on a sleeve", SitGround), new("rubbing their eyes", SitGround)),

        // ---- those who work for a whole quarter
        ["baker"] = new("carrying a tray of loaves to the inn", Tavern,
            new("waking the oven with brushwood"), new("sifting flour", Rub), new("kneading the dough", Rub), new("punching the dough down", Rub), new("shaping loaves", Rub), new("raking out the oven"),
            new("sliding loaves in with the peel", Rub), new("drawing the first batch"), new("tapping loaves on the bottom"),
            new("putting out the bread on the board"), new("weighing a loaf before the inspector does"), new("making a thirteenth for the dozen", Rub), new("baking the neighbours' pies"), new("setting the leaven for tomorrow"),
            new("scraping out the trough", Rub), new("brushing flour off everything", Sweep)),
        ["baker's boy"] = new("carrying hot rolls to a customer", Call,
            new("fetching brushwood for the oven"), new("carrying in sacks of flour"), new("greasing tins with a goose feather", Rub), new("kneading till their arms ache", Rub), new("burning their fingers on a tray"),
            new("eating a loaf that came out crooked", Eat), new("crying hot bread in the street", Talk), new("sweeping up flour", Sweep),
            new("throwing dough at the other boy"), new("being told off for it", Talk), new("carrying water for the dough"), new("scraping the peel clean", Rub), new("asleep on the flour sacks"), new("counting loaves into baskets")),
        ["baker's wife"] = new("bringing the priest his white loaf", Church,
            new("letting down the counter"), new("selling loaves over the counter", Talk), new("giving a child the broken bun", Talk), new("notching a tally stick"), new("telling somebody that yesterday's is half price", Talk),
            new("shaping buns with currants", Rub), new("brushing pies with egg"), new("counting farthings"),
            new("hearing what the whole street is up to", Talk), new("keeping a loaf back for a widow"), new("swatting flies"), new("covering the dough with a cloth"), new("scolding the boys"), new("reckoning flour against bread")),
        ["brewer"] = new("rolling a barrel to the inn", Tavern,
            new("tasting the well water", Drink), new("shovelling malt", Sweep), new("lighting the fire under the copper"), new("mashing in", Rub), new("running off the wort"), new("adding hops by the handful"),
            new("cooling the wort in the long trough"), new("pitching the yeast"), new("listening to the tuns work"),
            new("scrubbing a vat from the inside", Scrub), new("racking ale into barrels"), new("driving in a bung", Hammer), new("holding a cup up to the light"), new("chalking the strength on the barrel ends"),
            new("arguing with an innkeeper about the bill", Talk)),
        ["brewer's man"] = new("rolling a barrel to a customer", Call,
            new("carrying water to the copper"), new("raking the malt floor", Sweep), new("feeding the furnace"), new("shovelling out spent grain", Sweep), new("stirring with a paddle as long as a man", Rub),
            new("rolling empty barrels in"), new("smelling out a sour one"), new("rinsing barrels with a chain inside", Rub), new("drinking what is owed to them", Drink),
            new("loading the dray"), new("knocking on barrels to hear how full they are", Hammer), new("giving spent grain to somebody's pig"), new("mopping the floor", Sweep), new("sleeping it off behind the malt")),
        ["bath keeper"] = new("bringing clean towels to the almshouse", Almshouse,
            new("lighting the furnace"), new("trying the water with an elbow"), new("strewing herbs in the tubs"), new("crying that the water is hot", Talk), new("taking pennies at the door", Talk),
            new("hanging up a customer's coat"), new("cutting hair", Rub), new("shaving a chin", Rub), new("putting cups on somebody's back"),
            new("sending off a man who is too drunk to bathe", Point), new("counting the towels"), new("letting out the grey water"), new("scouring the tubs with sand", Scrub), new("telling a customer the hour is up", Talk)),
        ["bath maid"] = new("carrying a basket of towels to be washed", Call,
            new("carrying buckets of hot water"), new("filling the tubs"), new("folding towels"), new("wringing out towels", Rub), new("tying up bunches of birch twigs", SitGround), new("setting out soap and sponges"),
            new("washing an old woman's hair"), new("scrubbing the floor", Scrub), new("spreading rushes where it is slippery"),
            new("drying their hands on their apron"), new("laughing with the other maid"), new("hanging towels in the sun"), new("bringing a customer a cup of ale"), new("sweeping out the steam room", Sweep)),
        ["granary man"] = new("carrying a bushel of corn to a customer", Call,
            new("unlocking the granary"), new("turning the grain so that it does not heat", Sweep), new("measuring a bushel, level to the brim", Rub), new("setting rat traps", Scrub), new("chalking up what came in"),
            new("lending seed corn against a mark on a stick", Talk), new("letting corn run through their fingers"), new("mending sacks", SitGround),
            new("counting sacks and getting another number"), new("feeding the granary cat"), new("sweeping up spilt grain", Sweep), new("showing the alderman there is enough till summer", Talk), new("tying up sacks"),
            new("looking for the damp place in the roof", Point)),
        ["warden of the almshouse"] = new("bringing the dead man's coat to the priest", Church,
            new("waking the old people"), new("cutting the bread into equal parts"), new("listening to a complaint about the soup", Talk), new("writing down who coughs"), new("carrying in firewood"),
            new("asking a merchant for his old blankets", Talk), new("changing the straw"), new("reading a prayer to the bedridden"), new("sweeping the long room", Sweep),
            new("settling who may sit by the fire", Talk), new("counting the alms box"), new("helping somebody to the door and back"), new("mending a crutch", SitGround), new("stirring a very large pot")),
        ["ostler"] = new("leading a horse to be shod", Smithy,
            new("feeding the horses"), new("mucking out", Sweep), new("rubbing down a wet horse", Rub), new("picking a stone out of a hoof"), new("looking at a horse's teeth"), new("holding a rider's bridle"),
            new("measuring out oats"), new("swearing a horse is only six years old", Talk), new("oiling the harness", Rub),
            new("walking a horse with the colic"), new("asking a traveller how far he came", Talk), new("forking down hay", Rub), new("counting saddles"), new("watering the horses, two by two")),
        ["groom"] = new("bringing a hired horse's saddle to be mended", Call,
            new("carrying water to the horses"), new("brushing a mare till she shines", Rub), new("plaiting a tail"), new("spreading clean straw", Sweep), new("scraping mud off a gelding", Rub), new("being bitten, not badly"),
            new("forking dung on to the heap", Sweep), new("polishing bits", Rub), new("singing to a nervous colt"),
            new("playing dice behind the hay", Crouch), new("sleeping in the hay"), new("stitching a nosebag", SitGround), new("chasing hens out of the manger", Wave), new("wheeling out the barrow"))
    };

    private static readonly Pack BenchApprentice = Pack.Steps(
        new("opening up the shop"), new("sweeping out", Sweep), new("fetching and carrying for the master"), new("holding the other end"), new("doing the dull part", Rub), new("being shown it once more", Talk),
        new("spoiling a good piece and hiding it"), new("grinding the tools", Rub), new("trying it alone", Hammer),
        new("having their work looked at", Talk), new("doing it over again", Rub), new("minding the shop alone"), new("tidying the bench"), new("being told they are getting there", Talk));

    // ---------------------------------------------------------------- by the forge, at a desk, on the water

    private static readonly Dictionary<string, Trade> Places = new()
    {
        ["smith"] = new("bringing somebody their mended ploughshare", Call,
            new("blowing up the forge"), new("heating a bar till it is yellow"), new("at the anvil", Hammer), new("drawing out a hinge", Hammer), new("shoeing a horse", Hammer),
            new("quenching iron and stepping back from the steam"), new("making nails, forty to the heat", Hammer), new("welding a broken chain", Hammer), new("looking at a cracked ploughshare"),
            new("telling a farmer it is not worth mending", Talk), new("sharpening scythes", Rub), new("bending a horseshoe over the horn", Hammer), new("filing an edge", Rub), new("shovelling charcoal", Sweep),
            new("holding a hoof between their knees")),
        ["miller"] = new("bringing the priest his flour", Call,
            new("setting the sluice and the stones"), new("minding the stones"), new("pouring corn into the hopper"), new("feeling the flour between finger and thumb"), new("taking the miller's share"),
            new("being called a thief to their face", Talk), new("dressing a millstone", Hammer), new("greasing the shaft", Rub), new("tying up sacks of flour"),
            new("looking at the sky and the wind", Point), new("chasing rats with a broom", Sweep), new("mending a cog", Hammer), new("arguing over the weight of a sack", Talk), new("sweeping up flour dust", Sweep)),
        ["merchant"] = new("bringing a sample of cloth to a customer", Call,
            new("over the accounts"), new("reading a letter from the coast"), new("counting coins into piles"), new("weighing silver"), new("dictating a letter to a clerk"), new("feeling a bolt of cloth"),
            new("opening a bale from abroad"), new("sealing a bill with wax"), new("looking for a mistake of three shillings"),
            new("receiving a man with a proposal", Talk), new("working out what the war does to prices"), new("moving beads on the counting board"), new("tasting pepper to see if it is dust"),
            new("locking the strongbox and trying the lid"), new("asking when the ship is due", Talk)),
        ["clerk"] = new("carrying a writ across the square", Call,
            new("cutting a quill"), new("mixing ink"), new("copying a deed"), new("copying the same deed for the other side"), new("scraping out a mistake"), new("looking for a paper that was here yesterday"),
            new("writing down who owes what tax"), new("sanding a wet page"), new("keeping the minutes of a quarrel"),
            new("blowing on their fingers"), new("telling somebody to come back on Thursday", Talk), new("sealing letters"), new("drawing a face in the margin"), new("sorting the rolls")),
        ["alderman"] = new("bringing good news to a voter", Call,
            new("reading a petition about pigs"), new("listening to two neighbours and a drain", Talk), new("signing where the clerk points"), new("looking at the town's accounts"),
            new("speaking on the state of the bridge", Talk), new("choosing a new weighmaster"), new("trying the town's weights and measures"), new("being bowed to in the hall"),
            new("putting on the chain of office"), new("asking who is to pay for it", Talk), new("receiving a man from the next town", Talk), new("looking out of the window of the hall"), new("voting"),
            new("having a quiet word on the stairs", Talk)),
        ["sailor"] = new("carrying a sea chest to the inn", Tavern,
            new("working on the boat", Hammer), new("waiting for the tide"), new("coiling ropes"), new("patching a sail", SitGround), new("caulking a seam", Hammer), new("scrubbing the deck boards", Scrub),
            new("splicing a line", SitGround), new("tarring the rigging", Rub), new("bailing"),
            new("looking at the weather", Point), new("telling of a fish as long as the quay", Talk), new("pumping out the bilge", Rub), new("helping to land a cargo"), new("whistling and being told not to"), new("carving a whalebone", SitGround)),
        ["fisherman"] = new("carrying a basket of fish to a customer", Call,
            new("seeing to the nets"), new("mending nets", SitGround), new("baiting hooks", SitGround), new("looking the boat over for leaks"), new("sorting the catch", Scrub), new("gutting herring", Rub),
            new("salting herring in a barrel"), new("hanging nets to dry"), new("tying a new float on"),
            new("watching where the gulls go", Point), new("driving off a cat", Wave), new("tarring the boat", Rub), new("telling how big it was", Talk), new("fishing off the end with a line"), new("selling a pike to a cook", Talk)),
        ["innkeeper"] = new("bringing a sick guest's supper to the door", Call,
            new("tapping a new barrel", Hammer), new("telling guests where to put their boots", Talk), new("counting the empty jugs"), new("serving at the inn"), new("showing a merchant the good room"),
            new("telling a traveller there is only the hayloft", Talk), new("tasting the stew"), new("watering the wine a little"), new("throwing out a drunk", Point),
            new("chalking up a debt on the door"), new("hiding the good cheese"), new("settling a bet", Talk), new("biting a coin"), new("listening at the corner table"), new("asking who is to pay for the bench", Talk)),
        ["potboy"] = new("carrying a jug of ale to a customer", Call,
            new("scattering clean sand on the floor"), new("serving at the inn"), new("carrying six mugs at once"), new("wiping the tables", Rub), new("fetching wood for the big fire"), new("rinsing mugs in the tub"),
            new("turning the spit"), new("sleeping under the table for a moment"), new("bringing a guest's horse round"),
            new("mopping up ale", Sweep), new("carrying up hot water"), new("finishing what was left in a mug", Drink), new("being shouted for from three sides"), new("lighting the lantern by the door")),
        ["sells"] = new("bringing a good customer what they ordered", Call,
            new("setting out the stall"), new("crying their wares", Talk), new("haggling over a farthing", Talk), new("weighing with a thumb on the scale"), new("wrapping something up in a leaf"),
            new("keeping an eye on a boy's hands"), new("changing a coin that looks too light"), new("telling a neighbour what trade is like", Talk), new("shading the goods from the sun"),
            new("calling back a customer who walks off", Wave), new("eating at the stall", Eat), new("rearranging the stall so that it looks full"), new("letting an old woman have it for less", Talk),
            new("counting the takings behind their hand"), new("stamping their feet"), new("packing up what nobody wanted"))
    };

    /// <summary>What a stall adds to the crying of wares, by what it sells.</summary>
    private static readonly Dictionary<string, Bit[]> Wares = new()
    {
        ["cloth"] = [new("shaking out a length of blue"), new("measuring by the ell"), new("swearing it will not shrink", Talk), new("holding a red up to a lady's face", Talk)],
        ["spices"] = [new("letting somebody smell the cinnamon"), new("weighing saffron by the grain"), new("grinding pepper", Rub), new("telling where the pepper grows, wrongly", Talk)],
        ["fish"] = [new("throwing water over the fish"), new("gutting a carp", Rub), new("keeping the cats off", Wave), new("swearing it was caught this morning", Talk)],
        ["cheese"] = [new("cutting a wedge to taste"), new("turning the cheeses"), new("scraping off the mould", Rub), new("telling somebody it is meant to smell", Talk)],
        ["pots"] = [new("knocking on a pot to show it is sound"), new("stacking jugs"), new("wrapping a bowl in straw", Scrub), new("paying nobody for the one that broke", Talk)],
        ["ribbons and pins"] = [new("measuring ribbon from nose to hand"), new("sticking pins in rows"), new("tying a bow on a small girl"), new("untangling the blue ribbons")],
        ["bread"] = [new("stacking loaves"), new("breaking a loaf to show the crumb"), new("selling the last of the buns", Talk), new("feeding crumbs to the sparrows")],
        ["apples"] = [new("polishing apples on a sleeve", Rub), new("picking out the bruised ones", Scrub), new("throwing a child an apple"), new("telling a cook which ones keep", Talk)],
        ["candles"] = [new("keeping the candles out of the sun"), new("counting candles by the dozen"), new("lighting one to show how clean it burns"), new("selling a stump to a student", Talk)],
        ["knives"] = [new("whetting a blade", Rub), new("cutting a hair to prove it"), new("showing how it folds", Talk), new("wiping fingerprints off the steel", Rub)],
        ["eggs and fowl"] = [new("holding eggs up to the light"), new("catching a hen that got out", Scrub), new("holding a goose by the wings"), new("telling somebody it is a young hen", Talk)],
        ["honey"] = [new("drawing honey off the comb"), new("licking the spoon", Eat), new("waving off the wasps", Wave), new("telling clover from heather by the taste", Talk)],
        ["leather"] = [new("bending a belt to show it will not crack", Rub), new("punching one more hole in a belt", Hammer), new("rubbing a purse with oil", Rub), new("letting somebody pull at a strap", Talk)],
        ["salt"] = [new("breaking up a block of salt", Hammer), new("scooping salt into a bag"), new("covering the salt against the damp"), new("explaining the salt tax", Talk)],
        ["herbs"] = [new("tying up bunches of sage"), new("sprinkling water on the parsley"), new("rubbing a leaf under somebody's nose", Talk), new("telling somebody what is good for a cough", Talk)]
    };

    public static readonly Pack StallShut = Pack.Of(
        new("making ready for the next market"), new("counting what is left in stock"), new("mending the awning"), new("writing off what has spoiled"), new("waiting for the carrier with new wares"),
        new("painting a new price board"), new("oiling the scales"), new("sorting the good from the not so good"), new("reckoning Wednesday against Saturday"),
        new("asking next door what they sold"), new("sewing small bags"), new("putting a new wheel on the barrow", Hammer), new("making up a customer's order"));

    private static readonly Dictionary<string, Trade> Made = new();
    private static readonly Trade Learning = new("carrying a finished piece to a customer", Call, BenchApprentice.Bits);

    static Trade()
    {
        foreach (var (name, trade) in Benches.Concat(Places)) Made[name] = trade;
        foreach (var (ware, own) in Wares)
        {
            // Something of their own after every third thing that all of them do.
            var steps = new List<Bit>();
            Bit[] all = Places["sells"].Steps.Bits;
            for (int i = 0; i < all.Length; i++)
            {
                steps.Add(all[i]);
                if (i % 3 == 1 && i / 3 < own.Length) steps.Add(own[i / 3]);
            }
            Made["sells " + ware] = new Trade("bringing a good customer what they ordered", Call, [.. steps]);
        }
        (Made["smith's journeyman"], Made["mayor"], Made["keeper of the granary"]) = (Places["smith"], Places["alderman"], Benches["granary man"]);
        Made["master of the guild"] = Made["factor"] = Made["gentleman"] = Places["merchant"];
    }

    /// <summary>What somebody of that trade does all day.</summary>
    /// <param name="called">As the card has it: "cooper", "journeyman cooper", "cooper's apprentice".</param>
    public static Trade Of(string called) =>
        Made.TryGetValue(called, out Trade? trade) || called.StartsWith("journeyman ") && Made.TryGetValue(called["journeyman ".Length..], out trade) ? trade
        : called.EndsWith("'s apprentice") ? Learning : Made["carpenter"];
}
