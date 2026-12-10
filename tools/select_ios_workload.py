"""Pick the newest .NET iOS workload whose required Xcode is installed on this Mac.

Each Microsoft.NET.Sdk.iOS manifest version starts with the iOS SDK it binds (26.2.x needs Xcode 26.2), and
the build rejects any other Xcode. CI images lag behind new workload releases, so installing the latest workload
can demand an Xcode the runner does not have. This script writes a workload rollback file pinned to a matching
manifest and exports the Xcode to select. Usage: python3 tools/select_ios_workload.py <rollback.json>
"""
import glob, json, os, re, sys, urllib.request

BAND = "10.0.100"  # .NET 10 iOS manifests are published under this feature band for every 10.0.x SDK.
url = f"https://api.nuget.org/v3-flatcontainer/microsoft.net.sdk.ios.manifest-{BAND}/index.json"
with urllib.request.urlopen(url, timeout=60) as response:
    manifests = [v for v in json.load(response)["versions"] if re.fullmatch(r"\d+\.\d+\.\d+", v)]

def key(version): return tuple(int(part) for part in version.split("."))

xcodes = {}
for path in glob.glob("/Applications/Xcode_*.app"):
    match = re.fullmatch(r"Xcode_(\d+)\.(\d+)(?:\.\d+)?\.app", os.path.basename(path))
    if match:
        xy = (int(match[1]), int(match[2]))
        if xy not in xcodes or path > xcodes[xy]: xcodes[xy] = path
print("Installed Xcode versions:", ", ".join(f"{a}.{b}" for a, b in sorted(xcodes)) or "none")
if not xcodes: sys.exit("No versioned Xcode installation was found under /Applications.")

exact = [v for v in manifests if key(v)[:2] in xcodes]
if exact:
    manifest = max(exact, key=key)
    xcode, validate = xcodes[key(manifest)[:2]], True
else:
    newest = max(xcodes)
    older = [v for v in manifests if key(v)[:2] <= newest]
    if not older: sys.exit(f"No iOS workload supports Xcode {newest[0]}.{newest[1]} or older.")
    manifest, xcode, validate = max(older, key=key), xcodes[newest], False
    print(f"::warning title=Xcode::No workload matches an installed Xcode exactly; using iOS workload {manifest} with Xcode {newest[0]}.{newest[1]} and skipping the Xcode version check")

with open(sys.argv[1], "w") as f: json.dump({"microsoft.net.sdk.ios": f"{manifest}/{BAND}"}, f)
with open(os.environ["GITHUB_ENV"], "a") as env:
    env.write(f"IOS_XCODE={xcode}\n")
    env.write(f"IOS_BUILD_PROPERTIES={'' if validate else '-p:ValidateXcodeVersion=false'}\n")
print(f"iOS workload manifest {manifest} with {xcode}")
