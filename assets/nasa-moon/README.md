# NASA lunar colour map

`moon_color_1k.png` — the Moon's near/far side albedo, downsampled to 1024x512 from the 2K
`lroc_color_poles` map in NASA's **CGI Moon Kit** (<https://svs.gsfc.nasa.gov/4720>), built from
Lunar Reconnaissance Orbiter data.

**Terms:** NASA Scientific Visualization Studio material is in the **public domain** and free to
use; NASA asks only that it be credited. Credit: *NASA's Scientific Visualization Studio*.

Equirectangular: longitude 0 at the centre of the near side, latitude +90 at the top. The renderer
maps it with the near side facing the planet, which is what tidal locking actually does.
Downsampled from 3.2 MB to 863 KB — the moon covers a couple of degrees of sky, so 1K is already
more than the disc can show even at the narrowest field of view.
