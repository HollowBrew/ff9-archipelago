import os
import time
import unittest

from tests.world._helpers import FFIXWorldTestCase, REPO_ROOT


class TestFFIXClient(FFIXWorldTestCase):
    def test_client_room_info_seed_name(self):
        """Verify FFIXContext forwards seed_name from RoomInfo to game clients and Connected payload."""
        from unittest.mock import patch
        from world import client as client_mod

        ctx = client_mod.FFIXContext(None, None)
        sent = []
        ctx.broadcast_to_game = lambda payload: sent.append(payload)
        ctx.sync_archipelago_ini = lambda: None
        ctx.send_msgs = lambda msgs: msgs
        ctx.game_clients.add(object())  # type: ignore[arg-type]
        ctx.slot = 1
        ctx.team = 0
        ctx.auth = "Hollow"
        ctx.items_received = []

        ctx.on_package("RoomInfo", {"seed_name": "95759804909167888032"})
        self.assertEqual(ctx.seed_name, "95759804909167888032")
        self.assertEqual(sent[0]["cmd"], "RoomInfo")
        self.assertEqual(sent[0]["seed_name"], "95759804909167888032")

        with patch.object(client_mod.asyncio, "create_task", side_effect=lambda coro: coro):
            ctx.on_package("Connected", {"slot_data": {}})
        connected_msgs = [m for m in sent if m.get("cmd") == "Connected"]
        self.assertEqual(len(connected_msgs), 1)
        self.assertEqual(connected_msgs[0]["seed_name"], "95759804909167888032")

    def test_client_gui_base_title(self):
        """Verify FFIXContext.make_gui() sets the client window base_title to Final Fantasy IX Client."""
        from world import client as client_mod

        ctx = client_mod.FFIXContext(None, None)
        ui_cls = ctx.make_gui()
        self.assertEqual(ui_cls.base_title, "Final Fantasy IX Client")

    def test_compat_does_not_import_common_client(self):
        """Verify world._compat never imports CommonClient/NetUtils during world discovery."""
        from world import _compat

        for attr in ("CommonContext", "ClientCommandProcessor", "get_base_parser", "gui_enabled", "server_loop"):
            self.assertFalse(hasattr(_compat, attr), f"world._compat unexpectedly defines {attr}")

        compat_path = os.path.join(REPO_ROOT, "world", "_compat.py")
        with open(compat_path, "r", encoding="utf-8") as f:
            compat_src = f.read()
        self.assertNotIn("CommonClient", compat_src)
        self.assertNotIn("NetUtils", compat_src)

    def test_sync_archipelago_ini_strips_ws_scheme(self):
        """Verify sync_archipelago_ini strips ws:// and wss:// schemes when writing Host/Port."""
        import tempfile
        from world import client as client_mod

        with tempfile.TemporaryDirectory() as tmpdir:
            for addr, expected_host, expected_port in (
                ("ws://localhost:38281", "localhost", "38281"),
                ("wss://archipelago.gg:54321/", "archipelago.gg", "54321"),
                ("127.0.0.1:40000", "127.0.0.1", "40000"),
            ):
                ctx = client_mod.FFIXContext(addr, None)
                ctx.auth = "Hollow"
                ctx.ff9_game_dir = tmpdir
                ctx.sync_archipelago_ini()
                with open(os.path.join(tmpdir, "archipelago.ini"), "r", encoding="utf-8") as f:
                    text = f.read()
                self.assertIn(f"Host = {expected_host}", text)
                self.assertIn(f"Port = {expected_port}", text)
                self.assertIn("AutoConnect = 0", text)

    def test_death_link_default_timestamp_is_unix_epoch(self):
        """Verify client.py populates a valid Unix timestamp when DeathLink payload omits time."""
        import asyncio
        import json
        from world import client as client_mod

        ctx = client_mod.FFIXContext(None, None)
        ctx.server = type("Srv", (), {"socket": type("Sock", (), {"closed": False})()})()
        sent_packets = []

        async def capture_send(msgs):
            sent_packets.extend(msgs)

        ctx.send_msgs = capture_send

        payload_line = (json.dumps({"cmd": "DeathLink", "source": "Zidane", "cause": "Test"}) + "\n").encode("utf-8")
        reader = asyncio.StreamReader()
        reader.feed_data(payload_line)
        reader.feed_eof()

        class DummyWriter:
            def write(self, _data):
                pass

            async def drain(self):
                pass

            def close(self):
                pass

            async def wait_closed(self):
                pass

        before = time.time()
        asyncio.run(ctx.handle_game_client(reader, DummyWriter()))
        after = time.time()

        bounce_msgs = [p for p in sent_packets if p.get("cmd") == "Bounce"]
        self.assertEqual(len(bounce_msgs), 1)
        dl_data = bounce_msgs[0]["data"]
        self.assertGreaterEqual(dl_data["time"], before - 1.0)
        self.assertLessEqual(dl_data["time"], after + 1.0)

    def test_received_items_include_player_name_and_flags(self):
        """Verify Connected and ReceivedItems bridge payloads include sender player_name and flags."""
        from unittest.mock import patch
        from world import client as client_mod

        ctx = client_mod.FFIXContext(None, None)
        sent = []
        ctx.broadcast_to_game = lambda payload: sent.append(payload)
        ctx.sync_archipelago_ini = lambda: None
        ctx.send_msgs = lambda msgs: msgs
        ctx.slot = 1
        ctx.team = 0
        ctx.auth = "Hollow"
        ctx.player_names = {1: "Hollow", 2: "Camp4r"}
        ctx.items_received = [
            {"item": 190265, "player": 2, "location": 100, "flags": 1},
            {"item": 190236, "player": 0, "location": 0, "flags": 0},
            {"item": 190264, "player": 0, "location": 0, "flags": 0},
        ]

        with patch.object(client_mod.asyncio, "create_task", side_effect=lambda coro: coro):
            ctx.on_package("Connected", {"slot_data": {}})

        connected_recv = [m for m in sent if m.get("cmd") == "ReceivedItems"]
        self.assertEqual(len(connected_recv), 1)
        items = connected_recv[0]["items"]
        self.assertEqual(items[0]["player_name"], "Camp4r")
        self.assertEqual(items[0]["flags"], 1)
        self.assertEqual(items[1]["player_name"], "Server")
        self.assertEqual(items[1]["flags"], 0)
        self.assertEqual(items[2]["player_name"], "Server")
        self.assertEqual(items[2]["flags"], 1)

        sent.clear()
        ctx.on_package(
            "ReceivedItems",
            {
                "index": 2,
                "items": [
                    {"item": 190239, "player": 3, "location": 200, "flags": 2},
                ],
            },
        )
        self.assertEqual(len(sent), 1)
        live_item = sent[0]["items"][0]
        self.assertEqual(live_item["player_name"], "Player 3")
        self.assertEqual(live_item["flags"], 2)


if __name__ == "__main__":
    unittest.main()
