"""
Archipelago Client for Final Fantasy IX (Steam PC Memoria Mod).

Enables native integration with ArchipelagoLauncher.exe.
Communicates with the in-game Memoria.Archipelago mod via a local TCP bridge (127.0.0.1:28929)
or synchronizes connection credentials directly to archipelago.ini.
"""

from __future__ import annotations

import asyncio
import json
import logging
import os
import sys
import time
from typing import Any, Optional

try:
    import colorama
except ImportError:
    colorama = None

try:
    import Utils
except ImportError:
    Utils = None

try:
    from CommonClient import (
        ClientCommandProcessor,
        CommonContext,
        get_base_parser,
        gui_enabled,
        handle_url_arg,
        logger,
        server_loop,
    )
    from NetUtils import ClientStatus
except ModuleNotFoundError as exc:
    if exc.name not in ("CommonClient", "NetUtils"):
        raise

    class ClientCommandProcessor:
        def __init__(self, ctx):
            self.ctx = ctx

        def output(self, text: str):
            print(text)

    class CommonContext:
        def __init__(self, server_address, password):
            self.server_address = server_address
            self.password = password
            self.server = None
            self.slot = None
            self.auth = None
            self.team = 0
            self.items_received = []
            self.exit_event = asyncio.Event()

        def make_gui(self):
            return type("MockManager", (), {"base_title": "Archipelago Text Client"})

        def run_gui(self):
            pass

        def run_cli(self):
            pass

        async def get_username(self):
            pass

        async def send_connect(self):
            pass

        async def send_msgs(self, msgs):
            pass

        async def shutdown(self):
            pass

    class ClientStatus:
        CLIENT_GOAL = 30

    gui_enabled = False
    logger = logging.getLogger("FFIXClient")

    def get_base_parser(*args, **kwargs):
        import argparse
        return argparse.ArgumentParser(*args, **kwargs)

    def handle_url_arg(args, parser=None):
        return args

    def server_loop(ctx):
        return asyncio.sleep(0)

from .items import item_table
from .locations import location_table

ITEM_ID_TO_NAME: dict[int, str] = {data.code: name for name, data in item_table.items() if data.code is not None}
LOCATION_ID_TO_NAME: dict[int, str] = {data.code: name for name, data in location_table.items() if data.code is not None}

BRIDGE_PORT = 28929


def extract_item_tuple(raw_item: Any) -> tuple[int, int, int, int]:
    """Safely extracts (item_id, player, location, flags) from NetworkItem or dict."""
    if hasattr(raw_item, "item"):
        return (
            getattr(raw_item, "item", 0),
            getattr(raw_item, "player", 0),
            getattr(raw_item, "location", 0),
            getattr(raw_item, "flags", 0),
        )
    elif isinstance(raw_item, dict):
        return (
            raw_item.get("item", 0),
            raw_item.get("player", 0),
            raw_item.get("location", 0),
            raw_item.get("flags", 0),
        )
    try:
        return (int(raw_item), 0, 0, 0)
    except Exception:
        return (0, 0, 0, 0)


class FFIXCommandProcessor(ClientCommandProcessor):
    """Text-client slash commands (/resync, /ff9) for inspecting and syncing the FF9 bridge."""

    def _cmd_resync(self):
        """Request the connected Final Fantasy IX game to re-sync its locations and state."""
        if isinstance(self.ctx, FFIXContext):
            self.ctx.request_game_resync()
            self.output("Sent re-sync request to Final Fantasy IX.")

    def _cmd_ff9(self):
        """Display connection status to Final Fantasy IX game."""
        if isinstance(self.ctx, FFIXContext):
            clients_count = len(self.ctx.game_clients)
            if clients_count > 0:
                self.output(f"Final Fantasy IX connected! ({clients_count} active bridge session)")
            else:
                self.output(f"Waiting for FF9 to be opened...")


class FFIXContext(CommonContext):
    """
    Archipelago CommonContext for Final Fantasy IX.
    Hosts the local TCP bridge server (127.0.0.1:28929) for the in-game Memoria mod,
    syncs archipelago.ini credentials, and relays items, checks, goal, and scout cache.
    """

    command_processor = FFIXCommandProcessor
    game = "Final Fantasy IX"
    items_handling = 0b111
    want_slot_data = True
    tags = {"AP"}

    def make_gui(self):
        """Returns a customized Kivy GameManager subclass so the window reads 'Final Fantasy IX Client'."""
        ui = super().make_gui()

        class FFIXManager(ui):
            base_title = "Final Fantasy IX Client"

        return FFIXManager

    def __init__(self, server_address: Optional[str], password: Optional[str]):
        super().__init__(server_address, password)
        self.game_clients: set[asyncio.StreamWriter] = set()
        self.bridge_server: Optional[asyncio.AbstractServer] = None
        self.slot_data: dict[str, Any] = {}
        self.scout_cache: dict[str, dict[str, Any]] = {}
        self.seed_name: Optional[str] = None
        self.ff9_game_dir: Optional[str] = self.find_game_dir()

    def find_game_dir(self) -> Optional[str]:
        """Locates Final Fantasy IX installation directory via Registry or common paths."""
        try:
            import winreg
            for root_key in (winreg.HKEY_LOCAL_MACHINE,):
                for subkey in (
                    r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 377840",
                    r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 377840",
                ):
                    try:
                        with winreg.OpenKey(root_key, subkey) as k:
                            loc, _ = winreg.QueryValueEx(k, "InstallLocation")
                            if loc and os.path.exists(loc):
                                return loc
                    except OSError:
                        pass
        except Exception:
            pass

        candidates = [
            r"C:\Program Files (x86)\Steam\steamapps\common\Final Fantasy IX",
            r"C:\Program Files\Steam\steamapps\common\Final Fantasy IX",
            r"D:\SteamLibrary\steamapps\common\Final Fantasy IX",
            r"E:\SteamLibrary\steamapps\common\Final Fantasy IX",
        ]
        for path in candidates:
            if os.path.isdir(path):
                return path
        return None

    def sync_archipelago_ini(self):
        """Synchronizes active server credentials to archipelago.ini as a fallback."""
        if not self.ff9_game_dir:
            return
        ini_path = os.path.join(self.ff9_game_dir, "archipelago.ini")
        try:
            host = "127.0.0.1"
            port = 38281
            if self.server_address:
                raw = self.server_address.strip()
                if "://" in raw:
                    raw = raw.split("://", 1)[1]
                raw = raw.split("/", 1)[0]
                parts = raw.rsplit(":", 1)
                if parts[0]:
                    host = parts[0]
                if len(parts) > 1:
                    try:
                        port = int(parts[1])
                    except ValueError:
                        pass

            content = f"""; Final Fantasy IX Archipelago Mod Configuration
; Automatically synced by Final Fantasy IX Archipelago Launcher Client
; The Launcher Client connects via the local bridge; press F5 in-game for manual direct-connect fallback.
[Archipelago]
Host = {host}
Port = {port}
Slot = {self.auth or 'Zidane'}
Password = {self.password or ''}
AutoConnect = 0
"""
            with open(ini_path, "w", encoding="utf-8") as f:
                f.write(content)
            logger.debug(f"Synced connection configuration to {ini_path}")
        except Exception as e:
            logger.debug(f"Could not update archipelago.ini: {e}")

    async def server_auth(self, password_requested: bool = False):
        if password_requested and not self.password:
            await super().server_auth(password_requested)
        await self.get_username()
        await self.send_connect()

    def on_package(self, cmd: str, args: dict):
        parent_on_package = getattr(super(), "on_package", None)
        if parent_on_package:
            parent_on_package(cmd, args)

        if cmd == "RoomInfo":
            seed = args.get("seed_name") or args.get("seed") or getattr(self, "seed_name", None)
            if seed:
                self.seed_name = seed
                if self.game_clients:
                    self.broadcast_to_game({
                        "cmd": "RoomInfo",
                        "seed_name": self.seed_name,
                    })

        elif cmd == "Connected":
            self.slot_data = args.get("slot_data", {})
            self.scout_cache.clear()
            logger.info(f"Connected to Archipelago as slot '{self.auth}'!")
            self.sync_archipelago_ini()

            # Broadcast connection info to FF9
            self.broadcast_to_game({
                "cmd": "Connected",
                "slot": self.slot,
                "slot_name": self.auth,
                "team": self.team,
                "seed_name": getattr(self, "seed_name", None) or args.get("seed_name") or args.get("seed"),
                "slot_data": self.slot_data,
            })

            # Send all currently received items to FF9 (including empty list so client knows initial sync completed)
            payload_items = []
            if self.items_received:
                for idx, raw_item in enumerate(self.items_received):
                    item_id, item_player, item_loc, item_flags = extract_item_tuple(raw_item)
                    item_name = ITEM_ID_TO_NAME.get(item_id, f"Item {item_id}")
                    payload_items.append({
                        "item": item_id,
                        "name": item_name,
                        "player": item_player,
                        "location": item_loc,
                        "flags": item_flags,
                        "index": idx,
                    })
            self.broadcast_to_game({
                "cmd": "ReceivedItems",
                "items": payload_items,
            })

            # Scout all FFIX locations so the native dialog knows chest contents beforehand
            scout_ids = list(self.server_locations) if getattr(self, "server_locations", None) else list(LOCATION_ID_TO_NAME.keys())
            if scout_ids:
                asyncio.create_task(self.send_msgs([{
                    "cmd": "LocationScouts",
                    "locations": scout_ids,
                    "create_as_hint": 0,
                }]))

        elif cmd == "LocationInfo":
            locations = args.get("locations", [])
            scout_payload: dict[str, dict[str, Any]] = {}
            for raw_item in locations:
                item_id, item_player, item_loc, item_flags = extract_item_tuple(raw_item)
                if hasattr(self, "item_names") and hasattr(self.item_names, "lookup_in_slot"):
                    item_name = self.item_names.lookup_in_slot(item_id, item_player)
                else:
                    item_name = ITEM_ID_TO_NAME.get(item_id, f"Item {item_id}")

                if hasattr(self, "player_names") and item_player in self.player_names:
                    recipient_name = self.player_names[item_player]
                else:
                    recipient_name = f"Player {item_player}"

                entry = {
                    "ItemName": item_name,
                    "RecipientName": recipient_name,
                    "IsLocal": (item_player == self.slot),
                    "IsProgression": bool(item_flags & 0b001),
                    "IsUseful": bool(item_flags & 0b010),
                    "Flags": int(item_flags),
                }
                loc_key = str(item_loc)
                self.scout_cache[loc_key] = entry
                scout_payload[loc_key] = entry

            if scout_payload:
                self.broadcast_to_game({
                    "MessageType": "ScoutCache",
                    "Locations": scout_payload,
                })

        elif cmd == "ReceivedItems":
            items = args.get("items", [])
            index = args.get("index", 0)
            payload_items = []
            for item in items:
                item_id, item_player, item_loc, item_flags = extract_item_tuple(item)
                item_name = ITEM_ID_TO_NAME.get(item_id, f"Item {item_id}")
                payload_items.append({
                    "item": item_id,
                    "name": item_name,
                    "player": item_player,
                    "location": item_loc,
                    "flags": item_flags,
                })

            self.broadcast_to_game({
                "cmd": "ReceivedItems",
                "index": index,
                "items": payload_items,
            })

        elif cmd == "PrintJSON":
            text = self.raw_text(args.get("data", []))
            self.broadcast_to_game({
                "cmd": "PrintJSON",
                "text": text,
            })

        elif cmd == "Bounced":
            self.broadcast_to_game({
                "cmd": "Bounced",
                "data": args,
            })

    def raw_text(self, data: list) -> str:
        res = []
        for node in data:
            if isinstance(node, dict) and "text" in node:
                res.append(node["text"])
            elif isinstance(node, str):
                res.append(node)
        return "".join(res)

    def broadcast_to_game(self, msg: dict):
        line = json.dumps(msg) + "\n"
        data = line.encode("utf-8")
        stale = set()
        for writer in self.game_clients:
            try:
                writer.write(data)
            except Exception:
                stale.add(writer)
        for s in stale:
            self.game_clients.discard(s)

    def request_game_resync(self):
        self.broadcast_to_game({"cmd": "Resync"})

    async def start_bridge_server(self, host: str = "127.0.0.1", port: int = BRIDGE_PORT):
        """Starts local TCP server to communicate with Memoria game mod."""
        try:
            self.bridge_server = await asyncio.start_server(self.handle_game_client, host, port)
            logger.info("Waiting for FF9 to be opened...")
            async with self.bridge_server:
                await self.bridge_server.serve_forever()
        except asyncio.CancelledError:
            pass
        except Exception as e:
            logger.warning(f"Bridge server notice on {host}:{port}: {e}")

    async def handle_game_client(self, reader: asyncio.StreamReader, writer: asyncio.StreamWriter):
        logger.info("Final Fantasy IX connected!")
        self.game_clients.add(writer)

        # Send current connection status to newly connected game client
        is_server_connected = hasattr(self, "server") and self.server and not getattr(self.server.socket, "closed", True) and self.slot is not None
        if is_server_connected:
            writer.write((json.dumps({
                "cmd": "Connected",
                "slot": self.slot,
                "slot_name": self.auth,
                "team": self.team,
                "seed_name": getattr(self, "seed_name", None),
                "slot_data": self.slot_data,
            }) + "\n").encode("utf-8"))

            if self.items_received:
                payload_items = []
                for idx, raw_item in enumerate(self.items_received):
                    item_id, item_player, item_loc, item_flags = extract_item_tuple(raw_item)
                    item_name = ITEM_ID_TO_NAME.get(item_id, f"Item {item_id}")
                    payload_items.append({
                        "item": item_id,
                        "name": item_name,
                        "player": item_player,
                        "location": item_loc,
                        "flags": item_flags,
                        "index": idx,
                    })
                writer.write((json.dumps({
                    "cmd": "ReceivedItems",
                    "items": payload_items,
                }) + "\n").encode("utf-8"))

            if self.scout_cache:
                writer.write((json.dumps({
                    "MessageType": "ScoutCache",
                    "Locations": self.scout_cache,
                }) + "\n").encode("utf-8"))
        else:
            writer.write((json.dumps({
                "cmd": "Status",
                "connected": False,
                "message": "Launcher Client open, waiting for Archipelago server connection...",
            }) + "\n").encode("utf-8"))

        try:
            await writer.drain()
        except Exception:
            pass

        try:
            while not reader.at_eof():
                line = await reader.readline()
                if not line:
                    break
                try:
                    msg = json.loads(line.decode("utf-8"))
                except Exception:
                    continue

                cmd = msg.get("cmd")
                is_active = hasattr(self, "server") and self.server and not getattr(self.server.socket, "closed", True)

                if cmd == "LocationChecks":
                    locations = msg.get("locations", [])
                    if locations and is_active:
                        await self.send_msgs([{"cmd": "LocationChecks", "locations": locations}])

                elif cmd == "Goal":
                    if is_active:
                        await self.send_msgs([{"cmd": "StatusUpdate", "status": ClientStatus.CLIENT_GOAL}])
                        logger.info("Goal reached! Transmitted victory status to Archipelago.")

                elif cmd == "DeathLink":
                    source = msg.get("source", "Final Fantasy IX")
                    cause = msg.get("cause", "")
                    time_val = msg.get("time") or time.time()
                    if is_active:
                        await self.send_msgs([{
                            "cmd": "Bounce",
                            "tags": ["DeathLink"],
                            "data": {
                                "time": time_val,
                                "cause": cause,
                                "source": source,
                            }
                        }])

                elif cmd == "MapUpdate":
                    map_id = msg.get("map_id")
                    if isinstance(map_id, int) and not isinstance(map_id, bool) and map_id > 0 and is_active and self.slot is not None:
                        await self.send_msgs([{
                            "cmd": "Set",
                            "key": f"ff9_map_{self.team}_{self.slot}",
                            "default": 0,
                            "want_reply": False,
                            "operations": [{"operation": "replace", "value": map_id}],
                        }])

                elif cmd == "Sync":
                    if is_active and self.slot is not None:
                        writer.write((json.dumps({
                            "cmd": "Connected",
                            "slot": self.slot,
                            "slot_name": self.auth,
                            "team": self.team,
                            "seed_name": getattr(self, "seed_name", None),
                            "slot_data": self.slot_data,
                        }) + "\n").encode("utf-8"))
                        payload_items = []
                        if self.items_received:
                            for idx, raw_item in enumerate(self.items_received):
                                item_id, item_player, item_loc, item_flags = extract_item_tuple(raw_item)
                                item_name = ITEM_ID_TO_NAME.get(item_id, f"Item {item_id}")
                                payload_items.append({
                                    "item": item_id,
                                    "name": item_name,
                                    "player": item_player,
                                    "location": item_loc,
                                    "flags": item_flags,
                                    "index": idx,
                                })
                        writer.write((json.dumps({
                            "cmd": "ReceivedItems",
                            "items": payload_items,
                        }) + "\n").encode("utf-8"))
                        if self.scout_cache:
                            writer.write((json.dumps({
                                "MessageType": "ScoutCache",
                                "Locations": self.scout_cache,
                            }) + "\n").encode("utf-8"))
                        await writer.drain()

        except asyncio.CancelledError:
            pass
        except Exception as e:
            logger.debug(f"Bridge game client connection ended: {e}")
        finally:
            self.game_clients.discard(writer)
            try:
                writer.close()
                await writer.wait_closed()
            except Exception:
                pass
            logger.info("Final Fantasy IX disconnected.")


def launch(*launch_args):
    """Entry point invoked by ArchipelagoLauncher when launching 'Final Fantasy IX Client'."""
    async def main(args):
        ctx = FFIXContext(args.connect, args.password)
        if args.name:
            ctx.auth = args.name
        ctx.server_task = asyncio.create_task(server_loop(ctx), name="server loop")
        if gui_enabled and not getattr(args, "nogui", False):
            ctx.run_gui()
        ctx.run_cli()
        bridge_task = asyncio.create_task(ctx.start_bridge_server(), name="FFIXBridgeServer")
        await ctx.exit_event.wait()
        bridge_task.cancel()
        await ctx.shutdown()

    if Utils:
        Utils.init_logging("FFIXClient")
    parser = get_base_parser(description="Final Fantasy IX Archipelago Client")
    parser.add_argument("--name", default=None, help="slot name")
    parser.add_argument("url", nargs="?", help="archipelago:// connection link")
    args = handle_url_arg(parser.parse_args(launch_args), parser=parser)
    if colorama:
        colorama.init()
    asyncio.run(main(args))
    if colorama:
        colorama.deinit()


if __name__ == "__main__":
    launch()
