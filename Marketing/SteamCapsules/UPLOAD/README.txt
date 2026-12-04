REEF RUN - Steam images to upload (capsule v3 "Eclipse Strike", painted title), 2026-12-03

1_store/
  header_capsule_920x430.png      -> Header Capsule
  small_capsule_462x174.png       -> Small Capsule
  main_capsule_1232x706.png       -> Main Capsule
  vertical_capsule_748x896.png    -> Vertical Capsule
  page_background_1438x810.png    -> Page Background (optional)
2_library/
  library_capsule_600x900.png     -> Library Capsule
  library_header_920x430.png      -> Library Header
  library_hero_3840x1240.png      -> Library Hero (no text, as Steam requires)
  library_logo_1280x315.png       -> Library Logo (transparent PNG)

How to replace the old ones
 1. partner.steamgames.com > Apps & Packages > Reef Run > Edit Store Page > Graphical Assets.
 2. Store assets: drop each file from 1_store onto its slot (or click the slot and pick the file).
    Uploading into a slot replaces the image that is there.
 3. Library assets (same tab, further down, or the Library Assets section): drop each file from 2_library
    onto its slot. The header capsule and library header are both 920x430, so put each in its own slot by hand.
 4. Library logo: in the logo placement tool, choose "Centered" + "Bottom" and preview it over the hero.
 5. Publish tab > publish the changes. The store and library can take a few hours to show the new art
    (Steam's image caches).

Rebuild: Unity Tools > Marketing (the "Plate v3 - Eclipse Strike" shots in MarketingShowcase.unity), then
python ../source/compose_v3.py, then copy from ../v3/ into this folder.
The previous "Eclipse" set is kept in ../store, ../library, ../master.
