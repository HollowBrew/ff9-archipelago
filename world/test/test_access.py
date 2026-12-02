from .bases import FFIXTestBase


class TestFFIXAccess(FFIXTestBase):
    def test_gizamaluke_entrance(self) -> None:
        """Test Gizamaluke Grotto checks require Gizamaluke Bell."""
        locations = ["Gizamaluke/Cavern (Map 702) - Burmecian SoldierA [12] (Gizamaluke Bell)"]
        items = [["Gizamaluke Bell"]]
        self.assertAccessDependency(locations, items, only_check_listed=True)

    def test_ice_cavern_frozen_chests(self) -> None:
        """Test frozen Ice Cavern chests require Ice Cavern Pass and Unlock Vivi."""
        locations = [
            "Ice Cavern/Icicle Fiel (Map 303) - ChestA [17] (Potion)",
            "Ice Cavern/Icicle Fiel (Map 303) - ChestA [19] (Elixir)",
            "Ice Cavern/Ice Path (Map 304) - ChestA [16] (Leather Wrist)",
        ]
        items = [["Ice Cavern Pass", "Unlock Vivi"]]
        self.assertAccessDependency(locations, items, only_check_listed=True)

    def test_dali_mayors_key(self) -> None:
        """Test Dali Windmill locked room requires Progressive Dali Pass x2 and Mayor's Key."""
        locations = ["Dali/Windmill (Map 358) - Zidane [12] (Burman Coffee)"]
        items = [["Progressive Dali Pass", "Progressive Dali Pass", "Mayor's Key"]]
        self.assertAccessDependency(locations, items, only_check_listed=True)

    def test_earth_shrine_boss(self) -> None:
        """Test Earth Shrine boss check requires Earth Mirror and a way to reach Outer Continent."""
        locations = ["Earth Shrine - Boss: Earth Guardian"]
        items = [
            ["Earth Mirror", "Continental Gate Key", "Progressive Chocobo", "Progressive Chocobo", "Progressive Chocobo"],
            ["Earth Mirror", "Blue Narciss", "Progressive Chocobo", "Progressive Chocobo", "Progressive Chocobo"],
            ["Earth Mirror", "Progressive Airship"],
        ]
        self.assertAccessDependency(locations, items, only_check_listed=True)

    def test_memoria_boss(self) -> None:
        """Test Memoria checks require all 4 mirrors, Memoria Shard, and Invincible or Sky Chocobo."""
        locations = ["Memoria - Boss: Nova Dragon"]
        items = [
            ["Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror", "Memoria Shard", "Progressive Airship", "Progressive Airship"],
            ["Earth Mirror", "Fire Mirror", "Water Mirror", "Wind Mirror", "Memoria Shard", "Progressive Chocobo", "Progressive Chocobo", "Progressive Chocobo", "Progressive Chocobo", "Progressive Chocobo"],
        ]
        self.assertAccessDependency(locations, items, only_check_listed=True)
