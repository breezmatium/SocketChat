#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Простой Python-клиент для ChatSocket-сервера.

Протокол: [uint16 little-endian длина][UTF-8 JSON]
Дискриминатор полиморфных пакетов лежит в поле "t":
    "chat"        -> MessagePacket        {Text}
    "login"       -> LoginPacket          {Name}
    "join_room"   -> JoinRoomPacket       {OwnerId}
    "create_room" -> CreateRoomPacket     {Name}
    "delete_room" -> DeleteRoomPacket     {OwnerId}  (клиент не заполняет — сервер берёт по соединению)
    "rooms"       -> RoomListPacket       {Rooms: {guid: {Item1: name, Item2: count}}}

Примеры запуска:
    python pyclient.py alice
    python pyclient.py alice --verbose
    python pyclient.py alice -c "/create test" -c "/sleep 0.5" -c "/update" -c "/sleep 0.5" -c "/rooms"
"""

import argparse
import json
import shlex
import socket
import struct
import sys
import threading
import time

MAX_PAYLOAD = 0xFFFF


def recv_exact(sock: socket.socket, size: int) -> bytes:
    """Прочитать ровно size байт или упасть, если соединение закрылось."""
    chunks = []
    remaining = size
    while remaining:
        chunk = sock.recv(remaining)
        if not chunk:
            raise ConnectionError("сервер закрыл соединение")
        chunks.append(chunk)
        remaining -= len(chunk)
    return b"".join(chunks)


class ChatClient:
    def __init__(
        self,
        host: str,
        port: int,
        name: str,
        verbose: bool = False,
        control_port: int = 0,
    ):
        self.host = host
        self.port = port
        self.name = name
        self.verbose = verbose
        self.rooms: dict = {}
        self.joined_room: str | None = None
        self.running = True
        self.control_port = control_port
        self._control_sock: socket.socket | None = None
        self._write_lock = threading.Lock()
        self._print_lock = threading.Lock()

        self.sock = socket.create_connection((host, port), timeout=10)
        self.sock.settimeout(None)

        self._reader = threading.Thread(target=self._read_loop, daemon=True)
        self._reader.start()

        if control_port:
            self._start_control()

    # ------------------------------------------------------------------ вывод
    def log(self, text: str) -> None:
        with self._print_lock:
            print(text, flush=True)

    # --------------------------------------------------------------- отправка
    def _send_frame(self, payload: bytes) -> None:
        if len(payload) > MAX_PAYLOAD:
            raise ValueError(f"пакет {len(payload)} байт не влезает в ushort")
        frame = struct.pack("<H", len(payload)) + payload
        with self._write_lock:
            self.sock.sendall(frame)

    def send(self, packet: dict) -> None:
        payload = json.dumps(packet, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
        self._send_frame(payload)
        if self.verbose:
            self.log(f">> {payload.decode('utf-8')}")

    def send_raw(self, text: str) -> None:
        """Отправить произвольный текст как тело пакета (для проверки устойчивости)."""
        self._send_frame(text.encode("utf-8"))
        self.log(f">> (raw) {text}")

    # ----------------------------------------------------------------- приём
    def _read_loop(self) -> None:
        try:
            while self.running:
                (length,) = struct.unpack("<H", recv_exact(self.sock, 2))
                payload = recv_exact(self.sock, length)
                self._handle(payload)
        except ConnectionError as exc:
            if self.running:
                self.log(f"\n[disconnect] {exc}")
        except OSError as exc:
            if self.running:
                self.log(f"\n[socket error] {exc}")
        finally:
            self.running = False

    def _handle(self, payload: bytes) -> None:
        try:
            text = payload.decode("utf-8")
        except UnicodeDecodeError as exc:
            self.log(f"\n[bad utf-8] {payload!r} ({exc})")
            return

        if self.verbose:
            self.log(f"<< {text}")

        try:
            packet = json.loads(text)
        except json.JSONDecodeError as exc:
            self.log(f"\n[bad json] {text!r} ({exc})")
            return

        kind = packet.get("t")

        if kind == "chat":
            self.log(packet.get("Text", ""))
        elif kind == "rooms":
            rooms = packet.get("Rooms") or {}
            self.rooms = rooms
            self.log(f"[rooms] {len(rooms)} шт.")
        else:
            self.log(f"\n[unknown packet] t={kind!r} {text}")

    # --------------------------------------------------------------- управление
    def _start_control(self) -> None:
        self._control_sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self._control_sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self._control_sock.bind(("127.0.0.1", self.control_port))
        self._control_sock.listen(5)
        self._control_sock.settimeout(0.5)
        thread = threading.Thread(target=self._control_loop, daemon=True)
        thread.start()
        self.log(f"[control] слушаю 127.0.0.1:{self.control_port}")

    def _control_loop(self) -> None:
        while self.running and self._control_sock is not None:
            try:
                conn, _ = self._control_sock.accept()
            except socket.timeout:
                continue
            except OSError:
                break
            threading.Thread(target=self._control_conn, args=(conn,), daemon=True).start()

    def _control_conn(self, conn: socket.socket) -> None:
        with conn:
            buffer = b""
            try:
                while self.running:
                    chunk = conn.recv(4096)
                    if not chunk:
                        break
                    buffer += chunk
                    while b"\n" in buffer:
                        line, buffer = buffer.split(b"\n", 1)
                        text = line.decode("utf-8", errors="replace").strip()
                        if not text:
                            continue
                        self.log(f"[control] {text}")
                        keep_running = self.execute(text)
                        conn.sendall(b"ok\n" if keep_running else b"bye\n")
                        if not keep_running:
                            self.close()
                            return
            except OSError:
                pass

    # -------------------------------------------------------------- команды
    def print_help(self) -> None:
        self.log(
            """
Команды:
  /rooms              - показать последний полученный список комнат
  /update             - запросить у сервера свежий список комнат
  /create <name>      - создать комнату
  /delete             - удалить свою комнату
  /join <индекс>      - войти в комнату (индекс из /rooms)
  /say <text>         - отправить сообщение (уходит как chat)
  /raw <json>         - отправить произвольный JSON как пакет (для тестов)
  /sleep <сек>        - подождать (полезно в скриптах)
  /verbose            - переключить показ сырых пакетов
  /exit               - выйти
  <текст без />       - отправить как сообщение в комнату
"""
        )

    def print_rooms(self) -> None:
        if not self.rooms:
            self.log("[rooms] список пуст")
            return

        lines = ["[rooms]"]
        for index, (room_id, info) in enumerate(self.rooms.items()):
            if isinstance(info, dict):
                room_name = info.get("Item1", "?")
                members = info.get("Item2", "?")
            else:
                room_name, members = info, "?"
            lines.append(f"  {index}. {room_name} - {members}/10  ({room_id})")
        self.log("\n".join(lines))

    def execute(self, line: str) -> bool:
        """Выполнить одну команду. Возвращает False, если пора выходить."""
        line = line.strip()
        if not line:
            return True

        if not line.startswith("/"):
            self.send({"t": "chat", "Text": line})
            return True

        try:
            parts = shlex.split(line)
        except ValueError as exc:
            self.log(f"[!] не смог разобрать строку: {exc}")
            return True

        command = parts[0].lower()
        args = parts[1:]

        if command in ("/exit", "/quit"):
            return False
        if command == "/help":
            self.print_help()
        elif command == "/update":
            self.send({"t": "rooms", "Rooms": {}})
        elif command == "/rooms":
            self.print_rooms()
        elif command == "/create":
            if not args:
                self.log("[!] нужно имя: /create <name>")
            else:
                self.send({"t": "create_room", "Name": " ".join(args)})
        elif command == "/delete":
            # клиент не знает свой Guid — сервер должен удалять комнату по user.Id из соединения
            self.send({"t": "delete_room"})
        elif command == "/join":
            if not args or not args[0].isdigit():
                self.log("[!] нужно: /join <индекс из /rooms>")
            else:
                index = int(args[0])
                room_ids = list(self.rooms.keys())
                if 0 <= index < len(room_ids):
                    self.send({"t": "join_room", "OwnerId": room_ids[index]})
                    self.joined_room = room_ids[index]
                else:
                    self.log(f"[!] нет комнаты с индексом {index} (в кеше {len(room_ids)})")
        elif command == "/say":
            if not args:
                self.log("[!] нужно: /say <text>")
            else:
                self.send({"t": "chat", "Text": " ".join(args)})
        elif command == "/raw":
            raw = line[len(parts[0]):].strip()
            if not raw:
                self.log("[!] нужно: /raw <json>")
            else:
                self.send_raw(raw)
        elif command == "/sleep":
            try:
                time.sleep(float(args[0]))
            except (IndexError, ValueError):
                self.log("[!] нужно: /sleep <секунды>")
        elif command == "/verbose":
            self.verbose = not self.verbose
            self.log(f"[verbose] {self.verbose}")
        else:
            self.log(f"[!] неизвестная команда: {command} (см. /help)")

        return True

    # ---------------------------------------------------------------- жизненный цикл
    def login(self) -> None:
        self.send({"t": "login", "Name": self.name})

    def close(self) -> None:
        self.running = False
        if self._control_sock is not None:
            try:
                self._control_sock.close()
            except OSError:
                pass
            self._control_sock = None
        try:
            self.sock.shutdown(socket.SHUT_RDWR)
        except OSError:
            pass
        try:
            self.sock.close()
        except OSError:
            pass


def main() -> int:
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except AttributeError:
        pass

    parser = argparse.ArgumentParser(description="Python-клиент для ChatSocket")
    parser.add_argument("name", nargs="?", default="tester", help="имя для регистрации")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=1337)
    parser.add_argument(
        "-c",
        "--command",
        action="append",
        default=[],
        metavar="CMD",
        help="выполнить команду после логина (можно указывать несколько раз)",
    )
    parser.add_argument("--verbose", action="store_true", help="печатать сырые пакеты в обе стороны")
    parser.add_argument("--wait", type=float, default=0.0, help="сколько секунд подождать после скрипта")
    parser.add_argument(
        "--control-port",
        type=int,
        default=0,
        help="локальный порт 127.0.0.1 для управления этим клиентом (0 = выключено)",
    )
    parser.add_argument(
        "--idle",
        action="store_true",
        help="не читать stdin, просто держать соединение (для управления через --control-port)",
    )
    args = parser.parse_args()

    client = ChatClient(
        args.host,
        args.port,
        args.name,
        verbose=args.verbose,
        control_port=args.control_port,
    )
    client.log(f"[connected] {args.host}:{args.port} as {args.name!r}")
    client.login()

    try:
        if args.idle or (args.control_port and not args.command):
            while client.running:
                time.sleep(0.2)
        elif args.command:
            for line in args.command:
                if not client.execute(line):
                    break
            if args.wait > 0:
                time.sleep(args.wait)
        else:
            client.print_help()
            while client.running:
                try:
                    line = input()
                except EOFError:
                    break
                if not client.execute(line):
                    break
    except KeyboardInterrupt:
        pass
    finally:
        client.close()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
