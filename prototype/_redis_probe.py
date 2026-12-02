import socket, sys

HOST, PORT = "10.0.0.10", 63791

def cmd(sock, *args):
    payload = b"*%d\r\n" % len(args)
    for a in args:
        b = a.encode()
        payload += b"$%d\r\n%s\r\n" % (len(b), b)
    sock.sendall(payload)
    return read_reply(sock)

def read_reply(sock):
    line = b""
    while not line.endswith(b"\r\n"):
        c = sock.recv(1)
        if not c:
            raise RuntimeError("connection closed")
        line += c
    t, rest = line[:1], line[1:-2]
    if t in b"+":
        return rest.decode()
    if t == b"-":
        return "ERR " + rest.decode()
    if t == b":":
        return int(rest)
    if t == b"$":
        n = int(rest)
        if n == -1:
            return None
        buf = b""
        while len(buf) < n + 2:
            buf += sock.recv(n + 2 - len(buf))
        return buf[:-2].decode("utf-8", "replace")
    if t == b"*":
        n = int(rest)
        if n == -1:
            return None
        return [read_reply(sock) for _ in range(n)]
    raise RuntimeError("bad reply: " + line.decode())

s = socket.create_connection((HOST, PORT), timeout=6)
print("TCP: connected", HOST, PORT)
print("PING:", cmd(s, "PING"))
print("DBSIZE:", cmd(s, "DBSIZE"))
info = cmd(s, "INFO", "server") or ""
for ln in info.split("\r\n"):
    if ln.startswith(("redis_version", "redis_mode", "os", "tcp_port", "uptime_in_seconds")):
        print(" " + ln)
ks = cmd(s, "INFO", "keyspace") or ""
print("KEYSPACE:")
print(ks.strip() or " (empty)")
cur = "0"
keys, shown = 0, []
for _ in range(30):
    rep = cmd(s, "SCAN", cur, "COUNT", "100")
    cur = rep[0]
    for k in rep[1]:
        keys += 1
        if len(shown) < 25:
            shown.append(k)
    if cur == "0":
        break
print("SCAN keys seen:", keys)
print("sample:", shown)
for k in shown[:6]:
    t = cmd(s, "TYPE", k)
    ttl = cmd(s, "TTL", k)
    print(f"  {k}  type={t} ttl={ttl}")
s.close()
