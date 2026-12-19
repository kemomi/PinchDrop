"""PinchDrop Live: Quest USB -> adb -> Mac -> iPhone USB hotspot."""
import asyncio
import ipaddress
import pathlib
import shutil
import subprocess
import sys

def run(*args):
    return subprocess.check_output(args,text=True).strip()

async def handle(reader, writer):
    async def pipe(src,dst):
        while True:
            chunk=await asyncio.wait_for(src.read(65536),15)
            if not chunk:
                break
            dst.write(chunk)
            await dst.drain()
    peer=None
    try:
        upstream,peer=await asyncio.open_connection("127.0.0.1",port)
        a=asyncio.create_task(pipe(reader,peer))
        b=asyncio.create_task(pipe(upstream,writer))
        _,pending=await asyncio.wait([a,b],return_when=asyncio.FIRST_COMPLETED)
        for job in pending:
            job.cancel()
        await asyncio.gather(a,b,return_exceptions=True)
    except OSError:
        pass
    finally:
        if peer:
            peer.close()
        writer.close()

async def serve():
    server=await asyncio.start_server(handle,ip,8765)
    print(f"iPhone Safari: http://{ip}:8765   Ctrl+C to stop",flush=True)
    async with server:
        await server.serve_forever()

if __name__=="__main__":
    ip="127.0.0.1"
    if "--local" not in sys.argv:
        for block in run("networksetup","-listallhardwareports").split("\n\n"):
            if "iPhone" in block and "Device: " in block:
                interface=block.split("Device: ")[1].splitlines()[0]
                try:
                    ip=str(ipaddress.IPv4Address(run("ipconfig","getifaddr",interface)))
                    break
                except subprocess.CalledProcessError:
                    continue
        if ip=="127.0.0.1":
            sys.exit("Connect iPhone by USB, enable Personal Hotspot, trust Mac and activate iPhone USB.")
    adb=shutil.which("adb") or next(iter(pathlib.Path("/Applications/Unity/Hub/Editor").glob(
        "*/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb")),None)
    if not adb:
        sys.exit("Install Android platform-tools.")
    port=int(run(adb,"-d","forward","tcp:0","tcp:8765"))
    try:
        asyncio.run(serve())
    except KeyboardInterrupt:
        pass
    finally:
        subprocess.run([adb,"-d","forward","--remove",f"tcp:{port}"])
