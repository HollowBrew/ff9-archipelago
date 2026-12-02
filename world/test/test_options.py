from .bases import FFIXTestBase


class TestFourMirrorsGoal(FFIXTestBase):
    options = {
        "goal": "four_mirrors",
    }


class TestAllPasses(FFIXTestBase):
    options = {
        "all_passes": True,
    }


class TestForgottenContinentStart(FFIXTestBase):
    options = {
        "starting_zone": "forgotten_continent",
        "awaken_chocobo": False,
    }


class TestAllSideQuestsEnabled(FFIXTestBase):
    options = {
        "chocobo_side_quest": True,
        "stellazzio_side_quest": True,
        "mognet_side_quest": True,
        "protect_ring_side_quest": True,
        "jump_rope_side_quest": True,
        "hippaul_racing_side_quest": True,
        "frog_catching_side_quest": True,
        "stiltzkin_side_quest": True,
        "excalibur_side_quest": True,
        "rank_s_side_quest": True,
        "excalibur_ii_side_quest": True,
        "card_tournament_side_quest": True,
        "superboss_checks": True,
        "randomize_hidden_chests": True,
        "randomize_cards": True,
        "randomize_gil_rewards": True,
    }
