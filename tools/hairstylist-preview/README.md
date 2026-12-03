# The stylist’s mirror

Open [index.html](index.html) locally. This study uses the first human male creator portrait. All 17 cuts share one bald painting. Each cut has one fit for all four dyes. The mirror remembers fit adjustments while switching between styles. Long, crop, and mohawk have fully painted counterparts for every dye. Bald shows the underlying painting. Other cuts show the original creator portrait for comparison.

The transparent hair material comes from the game’s human and elf hair atlases in [player UI art](../../art/player-ui). The red channel carries shading, blue marks the undyed feather, and alpha carries coverage. The material is embedded in JavaScript so a local browser can tint it without a web server. Crops use the tile bounds in ClassicUO’s PaintedPortraitLayers. The sample fits and four warm colour ramps are specific to this study.

## Painting brief

Built-in ImageGen used the cropped first creator portrait as its identity reference. The brief specified a rigid four-column, five-row grid of the same front-facing man with the same brows, freckles, jaw, black chin goatee, cloak, dark background and warm light. Columns were black, copper red, golden blond, and silvery white. Rows were long loose hair, short side-parted hair, a single shoulder braid, a shaved-sides mohawk, and bald. Newly exposed ears and shoulders were to be painted in. The native elven cut has two braids, so its preview uses the original creator portrait as the reference. The studio uses the other rows from that sheet.
