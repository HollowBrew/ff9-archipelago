from typing import Dict, List, TYPE_CHECKING

from ._compat import Entrance, Region

if TYPE_CHECKING:
    from . import FFIXWorld


STARTING_ZONE_REGIONS: Dict[int, str] = {
    0: "Eunorus Plains",    # Mist Continent (Outside Lindblum)
    1: "Donna Plains",      # Outer Continent (Outside Conde Petie)
    2: "Seaways Canyon",    # Forgotten Continent (Outside Oeilvert)
    3: "Gulug Mountains",   # Lost Continent (Outside Esto Gaza)
    4: "Palmnell Island",   # Salvage Archipelago (Outside Chocobo's Lagoon)
}

COASTAL_SUBCONTINENTS: List[str] = [
    # Mist Continent
    "Tuhanda Shores",
    "Eesistern Coast",
    # Outer Continent
    "Gegalrich Shores",
    "Dyshnose Shores",
    "Banyano Shores",
    "Shengalasta Shores",
    "Falstead Coast",
    "Commure Shores",
    # Lost Continent
    "Quelmiera Shores",
    "Ryuki Shores",
    # Salvage Archipelago
    "Palmnell Island",
    "Lanar Island",
]

AIRSHIP_LANDING_ZONES: List[str] = [
    # Mist Continent
    "Eunorus Plains",
    "King Ed Plains",
    "Bohden Heights",
    "Nolrich Heights",
    "Gunitas Basin",
    "Alexandria Plateau",
    "Bentini Heights",
    "Daines-Horse Basin",
    "Poppo Heights",
    "Vube Desert",
    # Outer Continent
    "Donna Plains",
    "Pualei Plains",
    "Lucid Plains",
    "Kiera Desert",
    "Triquai Plains",
    "Cazedil Plains",
    # Forgotten Continent (no shores — Airship / Sky Chocobo only)
    "Blairsurpass Plains",
    "Seaways Canyon",
    "Hadres Basin",
    "Gusty Valley",
    # Lost Continent
    "Gulug Mountains",
    "Fire Shrine Area",
    "Shimmering Island",
    # Salvage Archipelago
    "Palmnell Island",
    "Lanar Island",
    "Sacrobless Island",
]


def create_regions(world: "FFIXWorld") -> Dict[str, Region]:
    """
    Creates and connects the Open-World Disc 4 ("Free Enterprise") regional hierarchy
    for Final Fantasy IX using exact World Map sub-continents, coastal beaches,
    mountain barriers, and tunnel/gate connections.
    """
    player = world.player

    region_names = [
        "Menu",
        "Open Ocean",

        # Mist Continent Sub-Continents
        "Tuhanda Shores",
        "Eunorus Plains",
        "King Ed Plains",
        "Lachenta Wetlands",
        "Bohden Heights",
        "Bentini Heights",
        "Nolrich Heights",
        "Zamo Basin",
        "Gunitas Basin",
        "Alexandria Plateau",
        "Poppo Heights",
        "Daines-Horse Basin",
        "Vube Desert",
        "Eesistern Coast",

        # Mist Continent Towns & Dungeons
        "Alexandria (Disc 1)",
        "Alexandria (Disc 2)",
        "Alexandria (Disc 3)",
        "Alexandria (Disc 4)",
        "Evil Forest",
        "Ice Cavern",
        "Lindblum (Disc 1)",
        "Lindblum (Disc 2)",
        "Lindblum (Disc 4)",
        "Dali (Disc 1)",
        "Dali (Disc 4)",
        "Treno (Disc 2)",
        "Treno (Disc 3)",
        "Gizamaluke Grotto",
        "Burmecia",
        "Cleyra",
        "Fossil Roo",

        # Outer Continent Sub-Continents
        "Donna Plains",
        "Gegalrich Shores",
        "Magdalene Forest",
        "Dyshnose Shores",
        "Pualei Plains",
        "Banyano Shores",
        "Lucid Plains",
        "Shengalasta Shores",
        "Falstead Coast",
        "Kiera Desert",
        "Triquai Plains",
        "Commure Shores",
        "Cazedil Plains",

        # Outer Continent Towns & Dungeons
        "Conde Petie",
        "Black Mage Village (Disc 2)",
        "Black Mage Village (Disc 4)",
        "Madain Sari",
        "Iifa Tree",
        "Desert Palace",

        # Forgotten Continent Sub-Continents & Dungeons (no shores)
        "Blairsurpass Plains",
        "Seaways Canyon",
        "Hadres Basin",
        "Gusty Valley",
        "Oeilvert",
        "Ipsen Castle",

        # Lost Continent Sub-Continents & Dungeons
        "Quelmiera Shores",
        "Ryuki Shores",
        "Gulug Mountains",
        "Fire Shrine Area",
        "Shimmering Island",
        "Esto Gaza",
        "Mount Gulug",
        "Terra",

        # Salvage Archipelago & Islands
        "Palmnell Island",
        "Lanar Island",
        "Sacrobless Island",
        "Daguerreo",

        # Airship, Sky & Endgame
        "Airship Travel",
        "Memoria",
        "Crystal World",
    ]

    regions: Dict[str, Region] = {}
    for name in region_names:
        regions[name] = Region(name, player, world.multiworld)

    starting_zone_opt = getattr(getattr(world, "options", None), "starting_zone", None)
    starting_zone_val = int(getattr(starting_zone_opt, "value", 0))
    start_region = STARTING_ZONE_REGIONS.get(starting_zone_val, "Eunorus Plains")

    connections = [
        # Spawn from Menu onto chosen Starting Zone
        ("Menu", start_region, "Start Game"),

        # --- Mist Continent Overworld Connections ---
        ("Eunorus Plains", "Tuhanda Shores", "Eunorus -> Tuhanda Shores"),
        ("Tuhanda Shores", "Eunorus Plains", "Tuhanda Shores -> Eunorus"),
        ("Eunorus Plains", "Lachenta Wetlands", "Eunorus -> Lachenta Wetlands"),
        ("Lachenta Wetlands", "Eunorus Plains", "Lachenta Wetlands -> Eunorus"),
        ("Tuhanda Shores", "Lachenta Wetlands", "Tuhanda Shores -> Lachenta"),
        ("Lachenta Wetlands", "Tuhanda Shores", "Lachenta -> Tuhanda Shores"),
        ("Eunorus Plains", "King Ed Plains", "Eunorus -> King Ed Plains"),
        ("King Ed Plains", "Eunorus Plains", "King Ed Plains -> Eunorus"),
        ("King Ed Plains", "Bohden Heights", "King Ed -> Bohden Heights"),
        ("Bohden Heights", "King Ed Plains", "Bohden Heights -> King Ed"),

        # Mist Mountain / Gate Barriers
        ("Eunorus Plains", "Poppo Heights", "Climb Eunorus -> Poppo Heights"),
        ("Poppo Heights", "Eunorus Plains", "Climb Poppo Heights -> Eunorus"),
        ("Eunorus Plains", "Bentini Heights", "Eunorus -> Bentini Heights"),
        ("Bentini Heights", "Eunorus Plains", "Bentini Heights -> Eunorus"),
        ("Bentini Heights", "Zamo Basin", "Bentini -> Zamo Basin"),
        ("Zamo Basin", "Bentini Heights", "Zamo Basin -> Bentini"),
        ("King Ed Plains", "Nolrich Heights", "King Ed -> Nolrich Heights"),
        ("Nolrich Heights", "King Ed Plains", "Nolrich Heights -> King Ed"),
        ("Eunorus Plains", "Nolrich Heights", "Climb Eunorus -> Nolrich Heights"),
        ("Nolrich Heights", "Eunorus Plains", "Climb Nolrich Heights -> Eunorus"),
        ("Nolrich Heights", "Gunitas Basin", "Nolrich -> Gunitas Basin"),
        ("Gunitas Basin", "Nolrich Heights", "Gunitas Basin -> Nolrich"),
        ("Gunitas Basin", "Alexandria Plateau", "Gunitas -> Alexandria Plateau"),
        ("Alexandria Plateau", "Gunitas Basin", "Alexandria Plateau -> Gunitas"),
        ("Eunorus Plains", "Daines-Horse Basin", "Climb Eunorus -> Daines-Horse Basin"),
        ("Daines-Horse Basin", "Eunorus Plains", "Climb Daines-Horse Basin -> Eunorus"),
        ("Daines-Horse Basin", "Vube Desert", "Climb Daines-Horse -> Vube Desert"),
        ("Vube Desert", "Daines-Horse Basin", "Climb Vube Desert -> Daines-Horse"),
        ("Vube Desert", "Eesistern Coast", "Vube Desert -> Eesistern Coast"),
        ("Eesistern Coast", "Vube Desert", "Eesistern Coast -> Vube Desert"),

        # Mist Continent Cities & Dungeons
        ("Eunorus Plains", "Lindblum (Disc 1)", "Enter Lindblum (Disc 1)"),
        ("Eunorus Plains", "Lindblum (Disc 2)", "Enter Lindblum (Disc 2)"),
        ("Eunorus Plains", "Lindblum (Disc 4)", "Enter Lindblum (Disc 4)"),
        ("Eunorus Plains", "Gizamaluke Grotto", "Enter Gizamaluke"),
        ("Gizamaluke Grotto", "Burmecia", "Path to Burmecia"),
        ("Daines-Horse Basin", "Burmecia", "Enter Burmecia"),
        ("Vube Desert", "Cleyra", "Enter Cleyra"),
        ("Nolrich Heights", "Dali (Disc 1)", "Enter Dali (Disc 1)"),
        ("Nolrich Heights", "Dali (Disc 4)", "Enter Dali (Disc 4)"),
        ("Nolrich Heights", "Ice Cavern", "Enter Ice Cavern"),
        ("Gunitas Basin", "Evil Forest", "Enter Evil Forest"),
        ("Alexandria Plateau", "Alexandria (Disc 1)", "Enter Alexandria (Disc 1)"),
        ("Alexandria Plateau", "Alexandria (Disc 2)", "Enter Alexandria (Disc 2)"),
        ("Alexandria Plateau", "Alexandria (Disc 3)", "Enter Alexandria (Disc 3)"),
        ("Alexandria Plateau", "Alexandria (Disc 4)", "Enter Alexandria (Disc 4)"),
        ("Bentini Heights", "Treno (Disc 2)", "Enter Treno (Disc 2)"),
        ("Bentini Heights", "Treno (Disc 3)", "Enter Treno (Disc 3)"),

        # Inter-Continental Land Tunnel (Eunorus Plains <-> Fossil Roo <-> Donna Plains)
        ("Eunorus Plains", "Fossil Roo", "Enter Fossil Roo"),
        ("Fossil Roo", "Donna Plains", "Emerge onto Outer Continent"),
        ("Donna Plains", "Fossil Roo", "Enter Fossil Roo from Outer"),
        ("Fossil Roo", "Eunorus Plains", "Emerge onto Mist Continent"),

        # --- Outer Continent Overworld Connections ---
        ("Donna Plains", "Gegalrich Shores", "Donna -> Gegalrich Shores"),
        ("Gegalrich Shores", "Donna Plains", "Gegalrich Shores -> Donna"),
        ("Gegalrich Shores", "Magdalene Forest", "Gegalrich -> Magdalene Forest"),
        ("Magdalene Forest", "Gegalrich Shores", "Magdalene Forest -> Gegalrich"),
        ("Donna Plains", "Dyshnose Shores", "Donna -> Dyshnose Shores"),
        ("Dyshnose Shores", "Donna Plains", "Dyshnose Shores -> Donna"),
        ("Donna Plains", "Pualei Plains", "Donna -> Pualei Plains"),
        ("Pualei Plains", "Donna Plains", "Pualei Plains -> Donna"),
        ("Donna Plains", "Lucid Plains", "Donna -> Lucid Plains"),
        ("Lucid Plains", "Donna Plains", "Lucid Plains -> Donna"),
        ("Pualei Plains", "Lucid Plains", "Pualei -> Lucid Plains"),
        ("Lucid Plains", "Pualei Plains", "Lucid Plains -> Pualei"),
        ("Lucid Plains", "Banyano Shores", "Lucid -> Banyano Shores"),
        ("Banyano Shores", "Lucid Plains", "Banyano Shores -> Lucid"),
        ("Donna Plains", "Kiera Desert", "Climb Donna -> Kiera Desert"),
        ("Kiera Desert", "Donna Plains", "Climb Kiera Desert -> Donna"),
        ("Lucid Plains", "Kiera Desert", "Climb Lucid -> Kiera Desert"),
        ("Kiera Desert", "Lucid Plains", "Climb Kiera Desert -> Lucid"),
        ("Kiera Desert", "Shengalasta Shores", "Kiera -> Shengalasta Shores"),
        ("Shengalasta Shores", "Kiera Desert", "Shengalasta Shores -> Kiera"),
        ("Kiera Desert", "Falstead Coast", "Kiera -> Falstead Coast"),
        ("Falstead Coast", "Kiera Desert", "Falstead Coast -> Kiera"),
        ("Kiera Desert", "Triquai Plains", "Kiera -> Triquai Plains"),
        ("Triquai Plains", "Kiera Desert", "Triquai Plains -> Kiera"),
        ("Commure Shores", "Cazedil Plains", "Commure -> Cazedil Plains"),
        ("Cazedil Plains", "Commure Shores", "Cazedil Plains -> Commure"),

        # Reef Chocobo (Tier 2) Shallow Water Crossing
        ("Shengalasta Shores", "Commure Shores", "Reef: Shengalasta -> Commure"),
        ("Commure Shores", "Shengalasta Shores", "Reef: Commure -> Shengalasta"),

        # Outer Continent Towns & Dungeons
        ("Donna Plains", "Conde Petie", "Enter Conde Petie"),
        ("Magdalene Forest", "Black Mage Village (Disc 2)", "Enter Black Mage Village (Disc 2)"),
        ("Magdalene Forest", "Black Mage Village (Disc 4)", "Enter Black Mage Village (Disc 4)"),
        ("Pualei Plains", "Iifa Tree", "Enter Iifa Tree"),
        ("Lucid Plains", "Madain Sari", "Enter Madain Sari"),
        ("Kiera Desert", "Desert Palace", "Enter Desert Palace"),

        # --- Forgotten Continent Overworld Connections (No Shores) ---
        ("Seaways Canyon", "Blairsurpass Plains", "Seaways -> Blairsurpass"),
        ("Blairsurpass Plains", "Seaways Canyon", "Blairsurpass -> Seaways"),
        ("Blairsurpass Plains", "Hadres Basin", "Climb Blairsurpass -> Hadres Basin"),
        ("Hadres Basin", "Blairsurpass Plains", "Climb Hadres Basin -> Blairsurpass"),
        ("Blairsurpass Plains", "Gusty Valley", "Climb Blairsurpass -> Gusty Valley"),
        ("Gusty Valley", "Blairsurpass Plains", "Climb Gusty Valley -> Blairsurpass"),
        ("Seaways Canyon", "Oeilvert", "Enter Oeilvert"),
        ("Hadres Basin", "Ipsen Castle", "Enter Ipsen Castle"),

        # --- Lost Continent Overworld Connections ---
        ("Quelmiera Shores", "Gulug Mountains", "Quelmiera -> Gulug Mountains"),
        ("Gulug Mountains", "Quelmiera Shores", "Gulug Mountains -> Quelmiera"),
        ("Quelmiera Shores", "Ryuki Shores", "Quelmiera -> Ryuki Shores"),
        ("Ryuki Shores", "Quelmiera Shores", "Ryuki Shores -> Quelmiera"),
        ("Ryuki Shores", "Fire Shrine Area", "Climb Ryuki -> Fire Shrine Area"),
        ("Fire Shrine Area", "Ryuki Shores", "Climb Fire Shrine Area -> Ryuki"),
        ("Gulug Mountains", "Esto Gaza", "Enter Esto Gaza"),
        ("Esto Gaza", "Mount Gulug", "Enter Mount Gulug"),

        # --- Salvage Archipelago & Terra ---
        ("Sacrobless Island", "Daguerreo", "Enter Daguerreo"),
        ("Shimmering Island", "Terra", "Enter Terra"),

        # --- Endgame ---
        ("Airship Travel", "Memoria", "Enter Memoria"),
        ("Memoria", "Crystal World", "Gate to Crystal World"),
    ]

    # Coastal hubs <-> Open Ocean (Blue Narciss / Sea Chocobo / Airship)
    for coast in COASTAL_SUBCONTINENTS:
        connections.append((coast, "Open Ocean", f"Sail: {coast} -> Open Ocean"))
        connections.append(("Open Ocean", coast, f"Sail: Open Ocean -> {coast}"))

    # Airship Travel <-> All landable overworld sub-continents
    connections.append(("Donna Plains", "Airship Travel", "Board Airship"))
    for zone in AIRSHIP_LANDING_ZONES:
        if zone != "Donna Plains":
            connections.append((zone, "Airship Travel", f"Board Airship from {zone}"))
        connections.append(("Airship Travel", zone, f"Land Airship at {zone}"))

    for source_name, target_name, entrance_name in connections:
        source_region = regions[source_name]
        target_region = regions[target_name]

        entrance = Entrance(player, entrance_name, source_region)
        entrance.connect(target_region)
        source_region.exits.append(entrance)

    return regions
