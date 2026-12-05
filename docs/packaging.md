# Installation, updates, and external helpers

[Archive evidence](../evidence/archives.json) records source-relative paths, SHA-256 identities, ZIP member metadata, Windows shortcut properties, primary MSI tables, and Java manifests. Paths below are relative to `D:\Grafix` unless otherwise stated. These are static observations from the supplied files. Installation effects, runtime decisions, and machine compatibility remain unverified.

## How the applications launch

The four short-name `.lnk` files point to `C:\Grafix\Contix10.mde`, `Gestix10.mde`, `Imobix10.mde`, and `Salix10.mde` respectively, using the Windows file association for Access databases. The descriptive shortcuts for all four instead point to `C:\Program Files (x86)\Common Files\Sagekey Software\StartAccess_2002.exe`. Their `-wait=0 -CMD="Software\GrafixSoft\..."` arguments select per-product configuration. Each primary MSI declares matching shortcut target and argument properties. The MSI registry table includes each product's runtime options, Access report and clipboard format definitions, and Jet 4.0 configuration, including a `SystemDB` entry. These are declared package settings, and the current machine's registry was outside the inspection scope. [Evidence `shortcuts` and `installers[].primaryMsi`](../evidence/archives.json)

The legacy installer layout has a compiled `.mde` front end, a separate `*BE.mdb` and an example database, plus the `.chm` help, product history, icon, splash bitmap, licence and `System.mdw` workgroup file. The `ContixDB`, `GestixDB`, `ImobixDB` and `SalixDB` directories accompany the supplied working snapshot. Root `.ldb` files are Access lock-file artifacts. Their presence alone provides no evidence of a live Access session. [Evidence `localCoreFiles`, `installers[].primaryMsi.files`, and `zipArchives`](../evidence/archives.json)

## Installer generations

`GRAFIX BULK INSTALL` contains four 32-bit PE launchers named `SetupContix.exe`, `SetupGestix.exe`, `SetupImobix.exe` and `SetupSalix.exe`. Each contains an embedded ZIP with 11 files. The nested setup configuration specifies the product MSI, `ACCESSRT.MSI` for Access Runtime, and an additional Windows Installer patch running `ArtSP3op.msp`. The same ZIP contains product and Office cabinets, a bootstrap `Setup.exe`, and legacy Windows Installer support binaries. The launcher executable itself was never invoked. [Evidence `installers[].embeddedZip` and `installers[].installIni`](../evidence/archives.json)

The four product MSI packages declare `ProductVersion` `10`, manufacturer `GrafixSoft`, shared launcher `StartAccess_2002.exe` `2.1.0.40`, and default installation directory `Grafix`. `ProductVersion` is a packaging property distinct from the application version in the histories. The primary MSI execute sequence declares file, shortcut, and registry operations and a custom action named `AddUsersFullControlToAcl` with the condition `NOT Installed AND VersionNT`. The installer tables show the declared action and condition. Actual permissions depend on installation and were not observed. [Evidence `installers[].primaryMsi`](../evidence/archives.json)

| Legacy package | Compiled app in primary MSI | Legacy `*BE.mdb` | Example database |
| --- | ---: | ---: | --- |
| Contix | 5,251,072 bytes | 540,672 bytes | `ex_cont.mdb` |
| Gestix | 5,730,304 bytes plus a second 5,709,824-byte entry | 749,568 bytes | `EX_GEST.MDB` |
| Imobix | 2,162,688 bytes | 598,016 bytes | `ex_imo.mdb` |
| Salix | 4,042,752 bytes | 524,288 bytes | `ex_sal.mdb` |

The Salix MSI also declares legacy `.DBF` and `.GOL` payloads, including `CLASIFIC.DBF`, `caen.dbf`, `210.dbf` and annex files. `GrafixSoft10.exe` and the root `unins000.exe` carry `Inno Setup` markers. That identifies a second packaging family in the supplied files. Its payload and the provenance relationship between these two binaries remain unverified. [Evidence `installers[].primaryMsi.files` and `installerMarkers`](../evidence/archives.json)

## Archives and update lineage

| Package | Static result |
| --- | --- |
| `Archives for install/GRAFIX BULK INSTALL-20261124T134421Z-1-001.zip` | 51 files and 313,886,734 expanded bytes. Legacy setup programs and loose Access front ends, back ends, examples, update databases, help, and launcher artifacts. |
| `Archives for install/Grafix-20261124T122653Z-1-001.zip` | 8,289 files and 2,048,926,466 expanded bytes. Aggregates include 7,200 files under `FacturiPrimite` and 523 under `SalixDB`. All selected top-level core payloads match the corresponding root files by SHA-256, including the four front ends and four base databases. This archive is evidence of a working-tree snapshot. |
| `contix.zip` | Despite its name, the outer ZIP contains Contix, Gestix and Salix front ends, base databases and update MDEs. It embeds `ActualizareContixGestixSalix.zip` and a February 2013 attachment ZIP. The inner combined update has byte differences in `Contix10.mde` and `Update_Contix.mde` relative to the outer payload. |
| `ActualizareContix_4.5.zip` and `ActualizareContix_4.7.zip` | Each has a Contix front end, back end and history. The former carries `Update_Contix.mde`, the latter `Utils.mde`. The archive named 4.7 and the loose root `Contix10 v4.7.mde` have different front-end byte lengths. |
| `Salix_21022023.zip` | Salix front end and base database. |
| `Aplicatii_02082023_Petrache.zip` | Contix, Gestix and Salix front ends with their back ends and histories, plus Contix and Gestix updaters and `Utils.mde`. |
| `actualizare 19.05.2025.zip` | Contains `Contix_19052025.zip`, `Gestix_19052025.zip` and `Imobix_19052025.zip`. Each nested package carries a front end, base database, history and `Utils.mde`. Imobix's four files match the working folder by SHA-256. Contix and Gestix front ends and base databases differ from the corresponding root files, while their histories and `Utils.mde` match. |
| `Grafix1.rar` and `Grafix2.rar` | Gestix bundles. `Grafix1.rar` has 51 files, including 49 `.mdb` files and one nested ZIP. `Grafix2.rar` has four files, including three `.mdb` files. |
| `Contix10pana la Martie 2022.rar` | One compiled MDE. |
| `dist.zip`, `dist_20130305.zip` and `dist/dist.rar` | DUKIntegrator distributions or snapshots. The RAR has 218 files, including 135 JARs. |
| `D394_02092020.zip`, `RTVAI.zip` and `Utils.zip` | Declaration helper, VAT registry data kit, and Access utility package respectively. `RTVAI.zip` contains `agenti.txt`, `istoric.txt`, a batch script and 7-Zip console executable. `Utils.zip` carries the utility MDE, bitmap and the same archived extraction helpers. |

Duplicate copies of `contix.zip`, `Aplicatii_02082023_Petrache.zip`, `RTVAI.zip`, `Utils.zip`, and the root and `lib` copies of `D394_02092020.zip` match by SHA-256. Update generations include loose compiled `Update_*.mde`, historical `Upd_*.mdb`, and distribution ZIPs. This shows multiple package shapes and binary identities. The file inventories do not resolve operation order, replacement rules, data migrations, or rollback behavior. [Evidence `zipArchives`, `rarArchives`, and `localCoreFiles`](../evidence/archives.json)

The supplied root histories label Contix 4.9 and Gestix 6.4 in May 2025, Imobix 1.7 in December 2017, and Salix 6.5 in July 2026. These are history entries. Executable identity is recorded separately because a matching history may accompany different compiled builds. [History file identities in `localCoreFiles`](../evidence/archives.json)

## Tax and portal helpers

### DUKIntegrator and declaration packs

The root and `dist` copies of `DUKIntegrator.jar` declare `general.Main` as the entry point. The bundled `DUKIntegrator.bat` references a packaged Java runtime and a distributable JAR using the literal placeholder `<cale_dist>`. The adjacent `CITESTE-MA.TXT` describes the historical Java 6 32-bit package and standalone invocation. Those files are documentation and deployment artifacts from the target. [Evidence `javaHelpers` and `localCoreFiles`](../evidence/archives.json)

The supplied `Instructiuni.txt` describes graphical invocation and these command-line operations. JDK `javap` also exposed `parseDocument`, `pdfCreation`, and `signPdf` in `general.Integrator` and `general.SuperIntegrator`.

| Mode | Documented operation |
| --- | --- |
| `-v` | Validate declaration XML and report errors or warnings. |
| `-p` | Validate declaration XML and generate a PDF. |
| `-s` | Validate declaration XML, generate a PDF, and apply an electronic signature using the configured credential mechanism. |

`D112Validator.jar`, `D112Pdf.jar`, `D394Validator.jar`, and `D394Pdf.jar` provide declaration-specific validator and PDF classes. The shared `lib` directory includes other declaration packs and Java libraries. `config` contains current-version data and smart-card provider configuration. `Download.jar` declares `download.Download` and exposes methods for reading version XML, downloading files, finalizing, undoing, and starting DUKIntegrator. That helps distinguish helper package updates from Access application updates. No certificate value, PIN, or network interaction was needed to establish these paths. [Evidence `javaHelpers`](../evidence/archives.json)

### ANAF OAuth and operational folders

`OAuth2-Anaf.exe` is a managed .NET PE. Static metadata shows `System.Windows.Forms`, `System.Net.Http` and `System.Security` references, plus `OAuth2_Anaf.Form1`, `Program`, `Token`, and `Util`. The token type declares access and refresh token properties with expiry, type and scope. `Util` declares `getToken`, `GetCertificat` and `WriteResponse`. Gestix's history describes ANAF web service and SPV data transfer changes in 6.4 and RO eFactura changes in 6.3. The working snapshot includes `FacturiPrimite`, `eTransport`, `declaratii` and `D394` directories. These facts support the presence of declaration preparation and portal workflows. The definitive helper invocation arguments, live endpoints, retry rules, and exact output conventions require additional call-path or runtime evidence. [Evidence `localCoreFiles` and snapshot `zipArchives`](../evidence/archives.json)

## Reproduce the archive inventory

From this project's root on Windows with Python 3.12 and an existing 7-Zip installation, run the following command. The script uses Windows Installer database read-only mode and WScript shortcut properties. The product MSI metadata reader needs a temporary copy of each embedded MSI. The source folder is opened for reads.

```powershell
python tools/inspect_packaging.py D:/Grafix evidence/archives.json
```

The archive inventory reads the central directory of the large Grafix ZIP and hashes selected core entries. It retains aggregate counts for operational folders. RAR listing uses installed 7-Zip rather than the supplied `7za.exe`. The full operational documents, secondary runtime MSI tables, and Inno installer payloads are outside this recorded inventory.
