# Third-party dependencies and redistribution

The MIT license in this repository covers original ThermalWatch material.
The project publishes source and a demonstration screenshot. It does not vendor
third-party source, DLLs, executable releases, coverage tools or a driver.

## Hardware monitor

[LibreHardwareMonitor v0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6)
provides the hardware API. Build.ps1 downloads the unmodified upstream
LibreHardwareMonitor.zip to a local, ignored directory or accepts that same archive offline.
SHA-256: 086d9f1b5a99e643edc2cfaaac16051685b551e4c5ac0b32a57c58c0e529c001

* [Source and license at the tag](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/v0.9.6/LICENSE)
* [Mozilla Public License 2.0](https://www.mozilla.org/en-US/MPL/2.0/)
* [Upstream third-party notices at the tag](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/v0.9.6/THIRD-PARTY-NOTICES.txt)

Some components have different terms. The upstream archive includes libraries
such as [HidSharp](https://www.nuget.org/packages/HidSharp/2.6.4),
[RAMSPDToolkit-NDD](https://www.nuget.org/packages/RAMSPDToolkit-NDD/1.4.2),
[DiskInfoToolkit](https://www.nuget.org/packages/DiskInfoToolkit/1.1.2) and
[BlackSharp.Core](https://www.nuget.org/packages/BlackSharp.Core/1.0.7).
These links identify dependencies and are not a complete binary distribution manifest.

## Separate driver and tooling

[PawnIO](https://pawnio.eu/) is installed independently by the user.
See its [GPL terms and special exception](https://github.com/namazso/PawnIO#license).
ThermalWatch uses the LibreHardwareMonitor API. It does not ship a driver,
driver installer or Pawn modules. The exception has conditions and does not
extend to every module or interface.

Windows and .NET Framework are prerequisites. The optional Microsoft
[dotnet-coverage tool](https://www.nuget.org/packages/dotnet-coverage/17.14.2)
runs separately during testing.

## Before distributing binaries

Do not publish bin/ as a release. It includes upstream files beyond those needed
at runtime. Inventory exactly what will be shipped, preserve all applicable
copyright notices, include required license texts and attribution, and provide
recipients with access to corresponding MPL-covered source (including any changes)
and clear instructions for obtaining it. Check the terms of each additional
component and any driver separately. No binary distribution has been cleared here.
