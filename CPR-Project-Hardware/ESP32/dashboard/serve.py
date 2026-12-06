# Bridge ESP32 UDP packets to a browser dashboard (browsers cannot receive UDP).
# Run: python3 serve.py   then open http://localhost:8000   (stdlib only, nothing to install)
# Do not run at the same time as Unity Play mode: both listen on UDP 8055.
# Every packet is saved to logs/session-<time>.jsonl. Optional note: python3 serve.py "pressed 5 cm with ruler"
import json
import os
import sys
import time
import queue
import socket
import threading
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

UDP_PORT, HTTP_PORT = 8055, 8000
clients = []  # one queue per open browser tab
lock = threading.Lock()


def open_log(folder, note):
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, time.strftime("session-%Y%m%d-%H%M%S.jsonl"))
    f = open(path, "a", encoding="utf-8", buffering=1)  # line-buffered: data survives Ctrl+C
    meta = {"type": "meta", "started": time.strftime("%Y-%m-%dT%H:%M:%S"), "note": note,
            "format": "raw 0..4095 = 0..70 mm, ms = ESP32 millis(), t = PC receive time"}
    f.write(json.dumps(meta, ensure_ascii=False) + "\n")
    return f, path


def udp_loop(log):
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    s.bind(("", UDP_PORT))
    while True:
        line = s.recv(64).decode(errors="ignore").strip()
        try:
            pid, raw, ms = map(int, line.split(","))
            rec = {"t": round(time.time(), 3), "id": pid, "raw": raw, "ms": ms, "depth_cm": round(raw / 4095 * 7, 2)}
        except ValueError:
            rec = {"t": round(time.time(), 3), "bad": line}
        log.write(json.dumps(rec) + "\n")
        with lock:
            for q in clients:
                try:
                    q.put_nowait(line)
                except queue.Full:  # slow tab: drop samples rather than grow memory
                    pass


class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/stream":
            return super().do_GET()
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.send_header("Cache-Control", "no-cache")
        self.end_headers()
        q = queue.Queue(maxsize=500)
        with lock:
            clients.append(q)
        try:
            while True:
                try:
                    self.wfile.write(f"data: {q.get(timeout=1)}\n\n".encode())
                except queue.Empty:
                    self.wfile.write(b": ping\n\n")  # detects closed tabs
                self.wfile.flush()
        except (BrokenPipeError, ConnectionResetError):
            pass
        finally:
            with lock:
                clients.remove(q)

    def send_head(self):
        # Session logs stay on this PC: anyone on the Wi-Fi can open the dashboard.
        # Compare resolved paths, lower-cased (macOS/Windows ignore case), so /LOGS or /x/../logs are blocked too.
        target = os.path.realpath(self.translate_path(self.path)).lower()
        logs = os.path.realpath(os.path.join(self.directory, "logs")).lower()
        if target == logs or target.startswith(logs + os.sep):
            self.send_error(404)
            return None
        return super().send_head()

    def log_message(self, *args):
        pass


def lan_ip():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        s.connect(("10.255.255.255", 1))  # no packet is sent; just picks the LAN interface
        return s.getsockname()[0]
    except OSError:
        return "127.0.0.1"
    finally:
        s.close()


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    log, log_path = open_log(os.path.join(here, "logs"), " ".join(sys.argv[1:]))
    threading.Thread(target=udp_loop, args=(log,), daemon=True).start()
    server = ThreadingHTTPServer(("", HTTP_PORT), partial(Handler, directory=here))
    print(f"Listening for ESP32 on UDP {UDP_PORT}")
    print(f"Dashboard: http://localhost:{HTTP_PORT}  (other devices: http://{lan_ip()}:{HTTP_PORT})")
    print(f"Saving data to {log_path}")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        log.close()
