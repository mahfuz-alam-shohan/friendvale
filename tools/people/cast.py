"""Who and what is in the game. Add a line here to add a head, a top or trousers."""
import os
SOURCE = os.environ.get("ROCKETBOX", "/home/claude/microsoft/microsoft-rocketbox")
WORK = os.environ.get("PEOPLE_WORK", "/home/claude/work/people")

# id: (source person, name to show)
HEADS = {
    "m": {"m01": "Male_Adult_12", "m02": "Male_Adult_10", "m03": "Male_Adult_08", "m04": "Male_Adult_17"},
    "f": {"f01": "Female_Adult_17", "f02": "Female_Adult_05", "f03": "Female_Adult_07", "f04": "Business_Female_01"},
}
TOPS = {
    "m": {"denim_jacket": "Male_Adult_12", "check_shirt": "Delivery_Male_01", "blue_shirt": "Male_Adult_08", "track_jacket": "Male_Adult_17",
          "red_henley": "Male_Adult_06", "hoodie": "Male_Adult_20", "blazer": "Male_Adult_07", "striped_polo": "Male_Adult_01"},
    "f": {"green_tee": "Female_Adult_17", "pink_blazer": "Female_Adult_05", "leather_jacket": "Female_Adult_04", "black_blazer": "Business_Female_01",
          "pink_shirt": "Female_Adult_01", "grey_tee": "Female_Adult_08", "wrap_cardigan": "Female_Adult_14", "zip_hoodie": "Female_Adult_12"},
}
BOTTOMS = {
    "m": {"light_jeans": "Male_Adult_12", "brown_trousers": "Male_Adult_04", "dark_trousers": "Male_Adult_08", "blue_jeans": "Male_Adult_17",
          "chinos": "Male_Adult_14", "khaki_shorts": "Male_Adult_01", "indigo_jeans": "Male_Adult_06"},
    "f": {"sky_jeans": "Female_Adult_17", "blue_jeans": "Female_Adult_05", "dark_jeans": "Female_Adult_14", "black_trousers": "Business_Female_01",
          "worn_jeans": "Female_Adult_08", "black_cargos": "Sports_Female_02", "denim_shorts": "Female_Adult_12", "khaki_boots": "Female_Adult_04"},
}
# A long top that needs slim legs under it: {"top": ["trousers it goes with", ...]}. None in the game now.
GOES_WITH = {}
# The one neck ring is the middle of these necks. Leave the list alone: a new one moves the cut of every head and top.
RING_FROM = {
    "m": ["Male_Adult_12", "Male_Adult_15", "Male_Adult_08", "Male_Adult_17", "Male_Adult_06", "Male_Adult_20", "Male_Adult_07", "Male_Adult_01"],
    "f": ["Female_Adult_17", "Female_Adult_05", "Business_Female_01", "Female_Adult_01", "Female_Adult_08", "Female_Adult_14", "Female_Adult_12"],
}
# Islands of the source's body sheet that the simple rule puts in the wrong half.
FORCE = {"Female_Adult_12": {7: "B", 10: "B"}}
# Made-up brand marks and prints to paint out: (left, top, right, bottom) in parts of the sheet.
# Then how far away (in parts of the sheet) the clean cloth to copy lies.
PAINT_OUT = {
    "Male_Adult_17": [(.505, .478, .585, .528, -.110, .0)],
    "Female_Adult_17": [(.525, .545, .575, .585, -.12, .0)],
    "Female_Adult_08": [(.40, .47, .62, .635, .0, -.36)],
}
# Prints of one colour to take off: part of the sheet, then the range of hue (0..179).
HUE_OUT = {"Female_Adult_12": [(.50, .52, .64, .68, 125, 165)]}
# Linings that touch the cloth in front of them: moved inwards. A box on the sheet (left, bottom, right, top) and metres.
LINING_IN = {"striped_polo": [(.33, .08, .68, .145, .005)]}
# Shirts with a hole at the back where the source person's hair hung over it.
FILL_BACK = ["grey_tee"]
# Shadows of long hair painted into the cloth: part of the sheet.
SHADE_OUT = {"Female_Adult_08": [(.415, .270, .590, .425)]}
