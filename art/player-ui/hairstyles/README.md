# Haven stylist portraits

Each JPEG contains complete paintings of one creator face. The mirror and the character portrait use the same images. Face numbers are the persistent IDs in `shared/AppearanceTemplates.cs`. Human and elven characters of the same sex share the cut order.

Pages are named `{face}-{page}.jpg`. Each cell is 192 by 256 pixels. Read cuts down the rows, four to a page. The last page contains the spiked and bald looks. Read dyes across the columns in black, red, blond and white order. Characters created with brown hair have an additional column so they can keep that colour when buying a cut. The original creator painting is used whenever both the original cut and hue match.

For a new study, give ImageGen the original creator portrait and the matching haircut guide. Ask for eighteen complete portraits in three rows of six, in catalogue order. Preserve the face, gaze, ears, clothes, facial hair, skin and lighting from the creator portrait. Use the guide for the haircut silhouettes. Paint the scalp hair in saturated turquoise so the packing tool can produce each final dye colour while retaining the painted strands. Reserve turquoise for scalp hair alone. End the last row with a bald portrait. Narumi and Mii's prototype sheets were painted directly in all four final colours.

Pack a study named for its face ID with `python3 tools/build_stylist_portraits.py 42-grid.png`. Check its rows visually against the guide. The tool accepts `--skip ROW,COLUMN` for an extra study in a row. Verify the shipped collection with `python3 tests/test_stylist_catalogue.py`.
