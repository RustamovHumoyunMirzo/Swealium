"""Pick the newest .NET iOS workload whose required Xcode is installed on this Mac.

The .NET iOS build only accepts the exact Xcode major.minor recorded as _RecommendedXcodeVersion in its SDK pack
(targets/Microsoft.iOS.Sdk.Versions.props), and that is not always the version in the workload's own number:
workload 26.2.10233 requires Xcode 26.3. CI images lag behind new workload releases, so installing the latest
workload can demand an Xcode the runner does not have. This script reads the real requirement from each candidate
pack on NuGet, newest first, writes a workload rollback file pinned to the first one whose Xcode is installed, and
exports that Xcode for the following steps.

Usage: python3 tools/select_ios_workload.py <rollback.json>
"""
import glob, io, json, os, re, sys, urllib.request, zipfile

BAND = "10.0.100"  # .NET 10 iOS manifests are published under this feature band for every 10.0.x SDK.
FEED = "https://api.nuget.org/v3-flatcontainer"
MAX_CANDIDATES = 10

def fetch(url):
    with urllib.request.urlopen(url, timeout=120) as response: return response.read()

def key(version): return tuple(int(part) for part in version.split("."))

def required_xcode(manifest):
    """Read _RecommendedXcodeVersion from the Microsoft.iOS.Sdk pack that ships with this manifest version."""
    major, minor = key(manifest)[:2]
    pack = f"microsoft.ios.sdk.net10.0_{major}.{minor}"
    try:
        data = fetch(f"{FEED}/{pack}/{manifest}/{pack}.{manifest}.nupkg")
    except Exception as error:
        print(f"  {manifest}: pack unavailable ({error})"); return None
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        props = archive.read("targets/Microsoft.iOS.Sdk.Versions.props").decode("utf-8")
    # Newer packs set the public RecommendedXcodeVersion and alias the private one to it.
    match = re.search(r"<_?RecommendedXcodeVersion>(\d+)\.(\d+)", props)
    return (int(match[1]), int(match[2])) if match else None

manifests = sorted((v for v in json.loads(fetch(f"{FEED}/microsoft.net.sdk.ios.manifest-{BAND}/index.json"))["versions"]
                    if re.fullmatch(r"\d+\.\d+\.\d+", v)), key=key, reverse=True)

xcodes = {}
for path in glob.glob("/Applications/Xcode_*.app"):
    match = re.fullmatch(r"Xcode_(\d+)\.(\d+)(?:\.\d+)?\.app", os.path.basename(path))
    if match:
        xy = (int(match[1]), int(match[2]))
        if xy not in xcodes or path > xcodes[xy]: xcodes[xy] = path
print("Installed Xcode versions:", ", ".join(f"{a}.{b}" for a, b in sorted(xcodes)) or "none")
if not xcodes: sys.exit("No versioned Xcode installation was found under /Applications.")

# A workload never requires an Xcode older than its own major.minor, so skip ones newer than every installed Xcode.
newest = max(xcodes)
candidates = [v for v in manifests if key(v)[:2] <= newest][:MAX_CANDIDATES]
choice = None
for manifest in candidates:
    xcode = required_xcode(manifest)
    print(f"  iOS workload {manifest} requires Xcode {xcode[0]}.{xcode[1]}" if xcode else f"  iOS workload {manifest}: requirement unknown")
    if xcode in xcodes:
        choice = (manifest, xcodes[xcode], True); break

if choice is None:
    # Nothing matches exactly: use the newest workload with the newest Xcode and skip the SDK's version gate.
    if not candidates: sys.exit(f"No iOS workload supports Xcode {newest[0]}.{newest[1]} or older.")
    choice = (candidates[0], xcodes[newest], False)
    print(f"::warning title=Xcode::No recent iOS workload matches an installed Xcode; using workload {choice[0]} with "
          f"Xcode {newest[0]}.{newest[1]} and ValidateXcodeVersion=false")

manifest, xcode, validate = choice
with open(sys.argv[1], "w") as f: json.dump({"microsoft.net.sdk.ios": f"{manifest}/{BAND}"}, f)
with open(os.environ["GITHUB_ENV"], "a") as env:
    env.write(f"IOS_XCODE={xcode}\n")
    env.write(f"IOS_BUILD_PROPERTIES={'' if validate else '-p:ValidateXcodeVersion=false'}\n")
print(f"Selected iOS workload {manifest} with {xcode}")
