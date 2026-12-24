# Device data for wiring-diagram symbols

Source data for the devices of real makers in `src/UILibrary.Wpf/Diagrams`: `Contactors.cs`, `MotorProtection.cs`, `ControlRelays.cs`, `TimeRelays.cs`,
`PowerSupplies.cs`, `FuseHolders.cs`, `TerminalBlocks.cs`, `CircuitBreakers.cs` and `SurgeProtectors.cs`. The tests compare those files with the lists below.

## Contactors

Read from the makers' circuit diagrams on 22 December 2026. All have the coil A1-A2 and three poles, input at the top.

| Types | Poles | Auxiliary contacts | Source |
|---|---|---|---|
| Schneider LC1D09, D12, D18, D25, D32, D38 | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | 13-14 NO, 21-22 NC | [S1B2573201-03](https://res.cloudinary.com/evoleska/image/upload/v1685548337/j0bo9sth3phktjuhf6ob.pdf), 04/2021, page 2 (screw); [W9 1378322 0211 A10](https://docs.rs-online.com/0fb3/A700000009478599.pdf), 04/2021, page 1 (spring) |
| ABB AF09 to AF16 -30-10 | 1L1-2T1, 3L2-4T2, 5L3-6T3 | 13-14 NO | ABB catalog 1SBC101463S0201 Rev. B, page 5/155, as reprinted in a [data sheet from the ABB library](https://library.e.abb.com/public/6a8c0a714c70494a85837e4b81755e1f/1SBC101438D0201.pdf), PDF page 11 |
| ABB AF09 to AF16 -30-01 | same | 21-22 NC | same |
| ABB AF26 to AF96 -30-00 | same | none | same |
| ABB AF26 to AF38 -30-11 | same | 13-14 NO, 21-22 NC | same |
| ABB AF09 to AF96 -30-22 | same | 13-14 NO, 21-22 NC, 31-32 NC, 43-44 NO | same |
| Siemens 3RT2016-1BB41 | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | 13-14 NO | [data sheet](https://shop.magnet.co.za//download-catalogue/siemens/s3rt2016-1bb41-document.pdf), 17 March 2022, page 8 |
| Siemens 3RT2016-1BB42 | same | 21-22 NC | [data sheet](https://shop.magnet.co.za//download-catalogue/siemens/s3rt2016-1bb42-document.pdf), 17 March 2022, page 8 |
| Siemens 3RT2026-1BB40 | same | 13-14 NO, 21-22 NC | data sheet 3RT2026-1BB40-0CC0, 13 May 2025, page 8, from docs.rs-online.com |
| Siemens 3RT2024-1AN24 | same | 13-14 NO, 21-22 NC, 31-32 NC, 43-44 NO | [data sheet](https://docs.rs-online.com/826c/A700000015003697.pdf), 18 September 2025, page 8 |
| Allen-Bradley 100-C09, C12, C16, C23 …10 | 1-2, 3-4, 5-6 | 13-14 NO | [100-TD013D-EN-P](https://www.electropoint.ch/web/content/60860), April 2015, pages 19 and 20 |
| Allen-Bradley 100-C09, C12, C16, C23 …01 | same | 21-22 NC | same |
| Allen-Bradley 100-C30 to C97 …00 | same | none | same |

- Several documents are the makers' own, but were downloaded from a distributor's site.
- ABB AF40 to AF96 in version -30-11 have the marks 13X-14X and 21X-22X. They are not in the library.
- Schneider sizes above D38 are not in the library: only a catalog of the older LC1-D40 to D150 was found.
- Coil polarity is in each device's notes. The Allen-Bradley pages show none for DC coils.

## Overload relays

Read from the makers' circuit diagrams on 22 December 2026. All have 95-96 NC and 97-98 NO.

| Types | Poles | Source |
|---|---|---|
| Schneider LRD01 to LRD35, LRD3322 to LRD4369 | 1-2, 3-4, 5-6 | TeSys catalog, 2001, [page 2/119](https://nonprod.docs.rs-online.com/88be/0900766b8140b5e3.pdf) (PDF page 12) |
| Schneider LR9D5367 to LR9D5569 | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | same |
| ABB TF42 | 1L1-2T1, 3L2-4T2, 5L3-6T3 | [2CDC106023D0201](https://static.rapidonline.com/pdf/28-3450.pdf), 12/2010, page 2 |
| ABB TF65, TF96 | same | [2CDC106069D0202](https://library.e.abb.com/public/3155f66b18434a5781f6d784ec858f46/2CDC106069D0202_Thermal%20overload%20relay%20TF65%20and%20TF96_VIDEO.pdf), 12/2022, page 2 |
| Siemens 3RU2116-0BB0, -0KB0, -1AB0, -1GB1 | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | Data sheets [-0KB0](https://cdn.shopify.com/s/files/1/0276/0700/7329/files/3RU2116-0KB0-datasheet.pdf), 14 April 2021, page 6; [-1GB1](https://docs.rs-online.com/8ae4/A700000007318904.pdf), 18 November 2023, page 5; [-0BB0](https://docs.rs-online.com/5b1e/0900766b814bb7f5.pdf); [-1AB0](https://static.datasheets.com/doc/23365233-siemens-3ru21161ab0-ds.pdf) |
| Allen-Bradley E100: 193-1EE, 193-1EF, 592-1EF | L1/1-T1/2, L2/3-T2/4, L3/5-T3/6 | [193-TD013B-EN-P](https://docs.rs-online.com/a29b/A700000007623632.pdf), August 2020, page 7 |

- The only Schneider source that could be opened is from 2001. It marks the LRD poles with numbers only; newer relays may have 1/L1 and so on.
- Siemens 3RU2116 also has the terminals A2 and 14/22, which the diagram shows as straight connections to the contactor above.
- The E100 source uses three sets of pole marks: 1 and 2, L1 and T1, and L1/1 and T1/2 (Figure 5). The library uses the last one.
- Not in the library: LR9D67 and LR9D69 (more terminals), and Allen-Bradley E1 Plus (no circuit diagram found).

## Motor breakers

Read on 22 December 2026. NO and NC are with the breaker off and not tripped. Each contact block is a device of its own.

| Types | Poles | Contact block | Contacts | Source |
|---|---|---|---|---|
| Schneider GV2ME, GV2P, GV3P | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | none | | [GV2, GV3, and GV7 catalog](https://docs.rs-online.com/d571/0900766b813b9136.pdf), 06/2010, pages 62 and 63 (PDF pages 58 and 59) |
| | | GVAE11, front | 13-14 NO, 21-22 NC | same |
| | | GVAN11, side | 31-32 NC, 43-44 NO | same |
| | | GVAD1010, side | 97-98 NO trip signal, 53-54 NO | same |
| ABB MS116, MS132 | 1L1-2T1, 3L2-4T2, 5L3-6T3 | none | | 1SXU000023C0202 Rev. A, March 2014, [page 4.17](https://assets.rs-online.com/v1699383276/Datasheets/cee3125f57ab565df8fe048f0729f283.pdf) (PDF page 19) |
| | | HKF1-11, front | 13-14 NO, 21-22 NC | same |
| | | HK1-11, right | 33-34 NO, 41-42 NC | same |
| | | SK1-11, right | 57-58 NO and 65-66 NC trip signal | same |
| Siemens 3RV2011-1DA15, -1KA15 | 1/L1-2/T1, 3/L2-4/T2, 5/L3-6/T3 | built in | 13-14 NO, 21-22 NC | Data sheets [-1DA15](https://static.mercateo.com/3d/ad2a47bdb38d422d92162af0181f7569/pdf/sie3rv2011-1da15_en.pdf), 12 March 2015, page 8; [-1KA15](https://media.onlinecomponents.com/productfiles/mf-sie/3rv20111ka15_datasheet_en.pdf), 24 September 2020, page 10 |
| Allen-Bradley 140MP-A | 1L1-2T1, 3L2-4T2, 5L3-6T3 | none | | [140-TD005H-EN-P](https://www.precision.tech/media/productattach/9/4/9454_18114_1.pdf), February 2025, pages 8 and 20 |
| | | AFA11, front | 13-14 NO, 21-22 NC | same |
| | | ASA11, right | 33-34 NO, 41-42 NC | same |
| | | ASAR11, right | 57-58 NO and 65-66 NC trip signal | same |

- Not in the library: Allen-Bradley 140MT. The document gives the numbers of its auxiliary contacts but not of its poles.
- Not in the library: ABB MS165, Schneider GV7, other contact blocks, shunt trips and undervoltage releases.
- GVAN11 has a second set of marks in brackets, 61-62 and 73-74. The source does not say when they apply.
- Several documents are the makers' own, but were downloaded from a distributor's site.

## Control relays

Read on 22 December 2026. Contacts are written common-NC-NO. The ids are the marks on the socket.

| Relay | Socket | Coil | Contacts | Source |
|---|---|---|---|---|
| Finder 55.32 | 94.02, 94.04 | A1-A2 | 11-12-14, 41-42-44 | [55 series](https://cdn.findernet.com/app/uploads/S55EN.pdf), IX-2026, pages 4 and 12 |
| Finder 55.33 | 94.03 | A1-A2 | 11-12-14, 21-22-24, 31-32-34 | same |
| Finder 55.34 | 94.04 | A1-A2 | 11-12-14 to 41-42-44 | same |
| Finder 40.31 | 95.03 | A1-A2 | 11-12-14 | [40 series](https://cdn.findernet.com/app/uploads/S40EN.pdf), VIII-2026, pages 3 and 14 |
| Finder 40.52 | 95.05 | A1-A2 | 11-12-14, 21-22-24 | same |
| Finder 38.51, 38.61 | built in | A1-A2 | 11-12-14 | [38 series](https://cdn.findernet.com/app/uploads/S38EN.pdf), I-2026, page 1 (PDF page 5) |
| Finder 38.52, 38.62 | built in | A1-A2 | 11-12-14, 21-22-24 | same, page 4 (PDF page 8) |
| Schneider RXM4AB2BD | not named | A1-A2 | 11-12-14 to 41-42-44 | [product data sheet](https://static.rapidonline.com/pdf/64-9814_v1.pdf), page 3 |
| Phoenix Contact PLC-RSC-24DC/21-21/MS | built in | A1-A2 | 11-12-14, 21-22-24 | [2910502](https://docs.rs-online.com/fde8/A700000013914171.pdf), 17 April 2025, pages 2 and 9 |
| Allen-Bradley 700-HC22 | 700-HN103, -HN104 | A1 (−), A2 (+) | 11-12-14, 41-42-44 | [700-TD552B-EN-P](https://rexel-cdn.com/Products/39147239-1945-4CEA-81AB-701556E71B40/39147239-1945-4CEA-81AB-701556E71B40.pdf), August 2018, pages 39 and 43 (PDF pages 1 and 5) |
| Allen-Bradley 700-HC22 | 700-HN128 | 13 (−), 14 (+) | 9-1-5, 12-4-8 | same |
| Allen-Bradley 700-HC14, -HC24 | 700-HN103, -HN104 | A1 (−), A2 (+) | 11-12-14 to 41-42-44 | same |
| Allen-Bradley 700-HC14, -HC24 | 700-HN128 | 13 (−), 14 (+) | 9-1-5, 10-2-6, 11-3-7, 12-4-8 | same |
| Omron MY2N, MY2IN | PYF08A-E, PYF08A-N | 13 (−), 14 (+) | 9-1-5, 12-4-8 | [J36I-E-01](https://assets.rs-online.com/v1698933296/Datasheets/7e1b9f476219a65e835713666ac979b7.pdf), 06/09, pages 265, 268 and 269 (PDF pages 7, 10 and 11) |
| Omron MY4N, MY4IN | PYF14A-E, PYF14A-N | 13 (−), 14 (+) | 9-1-5, 10-2-6, 11-3-7, 12-4-8 | same |
| Siemens 3RH2122-1FB40-1AA0 | | A1 (+), A2 (−) | 13-14 NO, 21-22 NC, 31-32 NC, 43-44 NO | [data sheet](https://docs.rs-online.com/1697/A700000016065943.pdf), 9 April 2026, page 7 |

- Coil polarity differs between makes. A diode or LED wired the wrong way round shorts the output or stays dark.
  - Finder's standard diode modules have + on A1. Allen-Bradley 700-HC and Omron MY..N have + on the other side, A2 or 14.
  - Omron types with N1 in the name have + on 13.
  - The Phoenix Contact input has a polarity, but the source does not say which terminal is +.
  - The Finder 38 series data sheet of 2026 calls the DC coils non-polarized. An older one marks A1 as +.
- Two-contact relays with 14-blade sockets have the second contact on 41-42-44, others on 21-22-24.
- Finder sockets of the 94 series show both sets of marks. The library uses 11-12-14. On 94.03 the other numbers are 7-1-4, 8-2-5, 9-3-6.
- In socket 95.05 the Finder 40.51 has its one contact on 21-12-14, and the 40.61 needs both sets in parallel above 10 A. Neither is in the library.
- Not in the library: Omron MY-GS-R, the newer version of the MY (its data sheets have no connection diagram), Siemens 3RH2122-1BB40 (its
  diagram has no readable marks), Schneider RXM with 2 or 3 contacts, relays with 8 or 11 round pins, and solid state versions.

## Time relays

Read on 22 December 2026. Contacts are written common-NC-NO, without power. All have their supply on A1 and A2.

| Relay | Kind | Other inputs | Contacts | Source |
|---|---|---|---|---|
| Finder 80.01, 80.51 | multifunction | B1 | 15-16-18 | [80 series](https://cdn.findernet.com/app/uploads/S80EN.pdf), IX-2025, pages 3, 6 and 10 |
| Finder 80.11 | on delay | | 15-16-18 | same, pages 4 and 10 |
| Finder 80.21 | interval | | 15-16-18 | same, pages 4 and 10 |
| Finder 80.41 | off delay with control signal | B1 | 15-16-18 | same, pages 4 and 10 |
| Finder 80.61 | true off delay | | 15-16-18 | same, pages 5 and 10 |
| Finder 80.91 | asymmetrical flasher | B1 | 15-16-18 | same, pages 5 and 10 |
| Finder 80.82 | star-delta | | 17-18 star, 17-28 delta, both NO | same, pages 5 and 10 |
| Siemens 3RP2505-1BW30 | multifunction | B1 | 15-16-18, 21/25-22/26-24/28 | [data sheet](https://docs.rs-online.com/94c9/A700000009410980.pdf) (German), 4 January 2023, page 5 |
| Siemens 3RP2505-1RW30 | multifunction, positively driven | B1 | 15-16-18, 25-26-28 | [data sheet](https://media.distributordatasolutions.com/siemenscomplete/2021q3/documents/32718c830b70f8f72c9ff2229bbc8a5840b3c393.pdf), 13 August 2021, page 6 |
| ABB CT-ERS.21 | on delay | | 15-16-18, 25-26-28 | [safety instructions](https://docs.rs-online.com/14ed/A700000014358452.pdf) 1SVC 730 050 M1000 B, 02/23, pages 3 to 5 |
| ABB CT-MVS.21 | multifunction | Y1/B1; Z1, Z2 | 15-16-18, 25/21-26/22-28/24 | same |
| ABB CT-MFS.21 | multifunction | Y1, X1, Z1, Z2 | 15-16-18, 25/21-26/22-28/24 | [2CDC111121D0201](https://library.e.abb.com/public/175363624914fdf5c12578d300214a28/2CDC111121D0201.pdf), page 9, and same |
| ABB CT-SDS.22 | star-delta | | 17-18, 17-28, both NO | [2CDC111093D0201](https://library.e.abb.com/public/f994091a552b84f8c125771f00410b32/2CDC111093D0201.pdf), page 3 |
| Schneider RE17RAMU | on delay | Y1 | 15-16-18 | [product data sheet](https://res.cloudinary.com/sonepar-fr/raw/upload/s--sGn4OcT---/v1/documents/1887/RE17RAMU_FICHE_1.pdf), page 5 |
| Schneider RE22R1MYMR | multifunction | X1, Y1; Z1, Z2 | 15-16-18 | [NHA6153900 03](https://docs.rs-online.com/7ec5/A700000008409948.pdf), 06-2020, page 6 |
| Schneider RE22R2MYMR | multifunction | X1, Y1; Z1, Z2 | 15-16-18, 25/21-26/22-28/24 | same |
| Schneider RE22R2QTMR | star-delta | | 15-16-18, 25-26-28 | same, pages 5 and 6 |
| Omron H3DT-N2 | multifunction | B1 | 15-16-18, 25/21-26/22-28/24 | [L191-E1-01](https://mm.digikey.com/Volume0/opasdata/d220001/medias/docus/451/H3DT-N2_DS.pdf), 10/2019, page 1 |

- Control inputs are not wired alike.
  - B1 (Finder, Siemens, Omron), Y1/B1 (ABB CT-MVS) and X1, Y1 (Schneider) are switched from the A1 side, so they carry the supply voltage.
  - On the ABB CT-MFS.21, X1 and Y1 go to Z2 through a volt-free contact. ABB forbids connecting X1, Y1, Z1 or Z2 to the supply.
- Star-delta contacts differ. On the Schneider RE22R2QTMR star is on 15-16, which is closed also without power, and delta on 25-28. On the
  Finder 80.82 both contacts are open without power.
- A second contact with two marks can be set to switch at once. As a timed contact it is 25-26-28, otherwise 21-22-24. The ids are both
  marks in the order of the maker; the slash on the ABB relays is ours.
- The Siemens A2 is there twice, on the same potential. The library has it once.
- The page read for the ABB CT-SDS.22 does not say in words which contact is star.
- Not in the library: Allen-Bradley 700-FE and 700-FS (no document could be opened), Finder 80.71 (solid state output), Schneider RE22R2QGMR
  (common 17 drawn on both contacts), plug-in time relays, and time relays that plug onto a contactor.

## Power supplies

Read on 22 December 2026. All are 24 V DC. Order as in the source, left to right.

Single phase:

| Types | Input | Output | DC OK contact | Other | Source |
|---|---|---|---|---|---|
| Siemens SITOP PSU100S 6EP1332-, 1333-, 1334-2BA20, 6EP1336-2BA10 | L1, N, PE | + + − − | 13-14 | | [Operating instructions](https://support.industry.siemens.com/dl/files/474/67476474/att_81236/v1/PSU100S_Handbuch_englisch_en-US.pdf), 07.2014, pages 10 and 12; [A5E50694671](https://cache.industry.siemens.com/dl/files/531/66270531/att_1107852/v1/A5E50694671-1-XB_OP-INST_SITOP-PSU100S-24V-25-5-10A_2022-06-21.pdf), 06.2022, page 2 |
| Phoenix Contact QUINT-PS/1AC/24DC/10/CO | L (+), N (−), PE | + + + − − − | 13-14 | I<IN, DC OK: active 24 V signals | [105398_en_02](https://www.perle.com/support_services/documentation_pdfs/power-supplies/db_en_quint_ps_1ac_24dc_10_co_105398_en_02.pdf), pages 10, 18 and 19 |
| PULS CP10.241, -C1, -S1, -S2, CP10.242 | N, L, PE | + + − − − | 13-14 | | [DS-CP10.241-EN](https://datasheet.octopart.com/CP10.242-PULS-datasheet-181139784.pdf), Aug. 2017, pages 9, 12 and 14 |
| Mean Well NDR-240 | TB1: 1 earth, 2 N, 3 L | TB2: 1, 2 −; 3, 4 + | none | | [NDR-240-SPEC](https://cdn.shopify.com/s/files/1/2241/3179/files/NDR-240-SPEC.PDF), 2020-10-20, page 4 |
| Mean Well SDR-240 | TB1: 1 earth, 2 N, 3 L | TB2: 3, 4 +; 5, 6 − | TB2: 1-2 | | [SDR-240-SPEC](https://www.power-supplies-australia.com.au/sites/default/files/specifications/MEAN%20WELL%20SDR-240%20DATA%20SHEET.pdf), 2025-02-17, page 2 |

Three phases:

| Types | Input | Output | DC OK contact | Other | Source |
|---|---|---|---|---|---|
| Siemens SITOP PSU300S 6EP1433-2BA20, 6EP1434-2BA10, 6EP1434-2BA20, 6EP1436-2BA10, 6EP1437-2BA20 | L1, L2, L3, PE | + + − − | 13-14 | | [Operating instructions](https://cache.industry.siemens.com/dl/files/992/109744992/att_910036/v1/A7587-A1-6-76_MANUAL_SITOP-PSU300S_en_us.pdf), 01.2014, pages 10 and 12; [A5E52071437](https://docs.rs-online.com/bbee/A700000010035148.pdf), 06.2022, pages 2 and 3 |
| Siemens SITOP modular 6EP1436-3BA00, 6EP1437-3BA00 | L1, L2, L3, PE | + + − − | none | Signals need an extra module | [Operating instructions](https://cache.industry.siemens.com/dl/files/909/68373909/att_91385/v1/modular_3ph__Handbuch_englisch_en-US.pdf), 03.2013, page 10 |
| Phoenix Contact QUINT-PS/3AC/24DC/20, also /CO | L1 (+), L2, L3 (−), PE | + + − − − | 13-14 | I<IN, DC OK: active signals | [2320924](https://asset.conrad.com/media10/add/160267/c1/-/en/000109308DS03/datasheet-109308-phoenix-contact-quint-ps-3ac24dc20co-rail-mounted-psu-din-24-v-dc-20-a-480-w-no-of-outputs1-x-conte.pdf), 10 November 2013, page 10; [103132_de_00](https://asset.conrad.com/media10/add/160267/c1/-/de/000511764DS01/datasheet-511764-phoenix-contact-quint-ps3ac24dc20-rail-mounted-psu-din-24-v-dc-20-a-480-w-no-of-outputs1-x-content-1.pdf), 09/2007, preliminary, pages 7 and 10 |
| PULS CT10.241, -C1 | L1, L2, L3, earth | + + − − | none, a light only | | [DS-CT10.241-EN](https://standardelectricsupply.com/userfiles/addocuments/2367460.pdf), Aug. 2022, page 10 |
| Allen-Bradley 1606-XL240E-3 | L1, L2, L3, earth | + + − − | none, a light only | | [1606-AP022A-EN-E](https://configurator.rockwellautomation.com/api/Doc/1606_XL240E_3.pdf), March 2003, photograph on page 1 |
| Mean Well TDR-240 | TB1: 1 L1, 2 L2, 3 L3, 4 earth | TB2: 1, 2 +; 3, 4 − | TB2: 5-6 | | [TDR-240-SPEC](https://meanwell.com/Upload/PDF/TDR-240/TDR-240-SPEC.PDF), 2026-11-30, page 4 |
| Mean Well TDR-480 | TB1: 1 earth, 2 L3, 3 L2, 4 L1 | TB2: 1, 2 +; 3, 4 − | option: CN25, 1-2 | | [TDR-480-SPEC](https://meanwell.com/Upload/PDF/TDR-480/TDR-480-SPEC.PDF), 2026-11-30, pages 3 and 4 |
| Mean Well TDR-960 | TB1: 1 earth, 2 L3, 3 L2, 4 L1 | TB2: 1, 2, 3 +; 4, 5, 6 − | CN205: 3-4 | CN205: 1 P−, 2 P+, current sharing | [TDR-960-SPEC](https://meanwell.com/Upload/PDF/TDR-960/TDR-960-SPEC.PDF), 2024-09-06, page 2 |

- **Mean Well TB1 is reversed between types.** Pin 1 is L1 on the TDR-240 and the earth on the TDR-480 and TDR-960.
- On TB2 the NDR-240 starts with −. The SDR-240 and all TDR types have + before −.
- The order of the PSU300S outputs is that of the 5 A type. The order of the SITOP modular outputs is not in the source.
- The option contact of the TDR-480 is not drawn.
- `TB2-3` in the library is pin 3 of block TB2. The hyphen is ours.
- `+2` and `−2` in a wire list are the second terminals marked + and −. The numbers are ours; the drawing shows the real mark.
- The order of the Siemens outputs is that of the types up to 10 A. The sources do not show it for all pins of the 6EP1336-2BA10.
- Only the coated `/CO` version of the Phoenix Contact unit is covered. The newer QUINT4 has other signal terminals.
- Not in the library: the single-phase Allen-Bradley 1606 and the 1606-XLE and -XLS for three phases, the 48 V SITOP 6EP1457-3BA00, Mean Well EDR-240 (only a preliminary data sheet
  of 2013 was found; it has + on TB2 pins 1 and 2), and redundancy or battery modules.

## Fuse holders

Read on 22 December 2026. The poles are listed from left to right, as top-bottom.

| Poles | ABB E 90 | Schneider TeSys DF |
|---|---|---|
| 1P | 1-2 | No marks shown |
| 1P+N | 1-2, N | N, 1-2 |
| 2P | 1-2, 3-4 | 1-2, 3-4 |
| 3P | 1-2, 3-4, 5-6 | 1-2, 3-4, 5-6 |
| 3P+N | 1-2, 3-4, 5-6, N | N, 1-2, 3-4, 5-6 |
| 4P | 1-2, 3-4, 5-6, 7-8 | Not in the catalog |

Sources: [ABB 2CSC444003B0204](https://library.e.abb.com/public/97494c34c6fa4a84b4a02f104488c1b8/2CSC444003B0204_E90NAM.pdf), wiring diagrams on
pages 26, 28 and 29, order codes on pages 24 and 25; [Schneider Electric 9080CT0801](https://nonprod.docs.rs-online.com/a757/0900766b810a552b.pdf), 2008, pages 3 to 5.

- **The neutral is on the right on ABB and on the left on Schneider.** The ABB `sx` types are not covered.
- Both makers mark only the upper end of the neutral. `N2` in a wire list is our name for the lower end.
- The Schneider catalog shows no marks for the single pole. `1` and `2` in a wire list are ours, and the drawing shows none.
- Load switching: ABB calls the E 90/32 designed for it (page 4: AC-22B at 400 V, AC-20B at 690 V). The E 90/50 and E 90/125 are AC-20B (page 6).
- The makers draw the fuse on an open blade. The North American drawing has an open blade with the fuse below it.
- No terminal marks were found in the sheets read for Mersen USCC and USM, Eaton Bussmann CH, Siemens 3NW7 and Allen-Bradley 1492-FB. They are not in the library.

## Terminal blocks

Read on 22 December 2026. **None of these documents shows terminal numbers.** The number on a terminal block is the marker the panel
builder adds. The ids are ours: `1a`-`1b` is the lower level, `2a`-`2b` the upper level, and `PEa`-`PEb` an earthed level
(`PE2a`-`PE2b` the second one). What the makers do show is the circuit inside:

| Block | Circuit | Source, page |
|---|---|---|
| Phoenix Contact UT 4 | Through | [3044102](https://d.otto.de/files/3b49cb83-ecc1-542b-a8f6-e37a4b9afabb.pdf), 5 |
| Phoenix Contact UTTB 4 | Two separate levels | [3044814](https://cdn.shopify.com/s/files/1/0267/5458/0554/files/3044814_DataSheet_557a93d9-229c-441a-9cf5-141fd58d81e9.pdf?1875), 5; [3044791](https://docs.rs-online.com/ad3b/A700000015847287.pdf), 7 |
| Phoenix Contact UT 4-HESILED 24 | Fuse, light in parallel | [3046537](https://assets.rs-online.com/v1699766274/Datasheets/8fd9d5a8569ca60315d70ef7edd6c1e8.pdf), 3 |
| Phoenix Contact UT 4-L/HESILED 24 | Lower level through; upper level fuse, light in parallel | [3214366](https://assets.rs-online.com/v1699723931/Datasheets/84ca1b447a06a97cd960956c27b598ed.pdf), 4 |
| WAGO 2002-1201 | Through | [data sheet](https://s3.amazonaws.com/shopforautomation.com/WAGO_DATASHEET/2002-1201.pdf), 1 |
| WAGO 2002-1207 | Through, joined to the rail | [data sheet](https://s3.amazonaws.com/shopforautomation.com/WAGO_DATASHEET/2002-1207.pdf), 1 |
| WAGO 2002-2201 | Two separate levels | [data sheet](https://s3.amazonaws.com/shopforautomation.com/WAGO_DATASHEET/2002-2201.pdf), 1 |
| WAGO 2002-2209 | Two joined levels, 4 connections, 1 potential | [data sheet](https://docs.rs-online.com/70cc/A700000010755322.pdf), 1 and 2 |
| WAGO 2002-1611 | Fuse | [data sheet](https://s3.amazonaws.com/shopforautomation.com/WAGO_DATASHEET/2002-1611.pdf), 1 |
| WAGO 2002-1911/1000-867 | Fuse, light in parallel | [data sheet](https://s3.amazonaws.com/shopforautomation.com/WAGO_DATASHEET/2002-1911_1000-867.pdf), 1 |
| Allen-Bradley 1492-P4, -PG4 | Through; through, joined to the rail | [1492-TD017C-EN-P](https://configurator.rockwellautomation.com/api/Doc/1492-td017c-en-p.pdf), 8 and 25 |
| Allen-Bradley 1492-PD4, -PD4C | Two separate levels; two joined levels | same, 36 and 37 |
| Allen-Bradley 1492-PDG4, -PDG4C | Lower level earth and upper level separate; both earth | same, 40 and 41 |
| Allen-Bradley 1492-PKD4 | Disconnect | same, 50 |
| Allen-Bradley 1492-PFB4, -PFB424, -448, -4120, -4250 | Fuse; the last four with a light in parallel | same, 91 |

- **Blocks that look alike differ inside**: 2002-2201 and 2002-2209, 1492-PD4 and -PD4C, 1492-PDG4 and -PDG4C.
- A blown fuse with a light still passes a small current. WAGO gives 2 mA for the 2002-1911/1000-867.
- The light is drawn as a lamp, whatever LEDs and resistors the maker shows.
- The points for plug-in jumpers are not drawn. Draw a wire for a jumper.
- `JoinedTerminals` holds the joined points, so wire numbers and potentials go through a block. Fuses and disconnects are not joined.
- The earth blocks are not joined to each other through the rail in the data, although the rail does so.
- Weidmüller is not in the library: its data sheets could not be opened.

## Circuit breakers

Read on 22 December 2026. The poles are listed from left to right, as top-bottom.

| Poles | ABB S 200 | Siemens 5SY | Siemens 5SJ4 -.HG (UL 489) | Schneider iC60N |
|---|---|---|---|---|
| 1P | 1-2 | 1-2 | 1-2 | 1-2 |
| 1P+N | 1-2, 3N-4N | 1-2, N-N | | Not found |
| 2P | 1-2, 3-4 | 1-2, 3-4 | 1-2, 3-4 | 1-2, 3-4 |
| 3P | 1-2, 3-4, 5-6 | 1-2, 3-4, 5-6 | 1-2, 3-4, 5-6 | 1-2, 3-4, 5-6 |
| 3P+N | 1-2, 3-4, 5-6, 7N-8N | 1-2, 3-4, 5-6, N-N | | Not found |
| 4P | 1-2, 3-4, 5-6, 7-8 | 1-2, 3-4, 5-6, 7-8 | | 1-2, 3-4, 5-6, 7-8 |

| Contact | Terminals | After a trip |
|---|---|---|
| ABB S2C-H6R, auxiliary | 11-12-14; 11-14 closed while on | As when off |
| ABB S2C-S/H6R, signal | 95-96-98 | **95-96 closed, 95-98 open** |
| Siemens 5ST3010 and 5ST3010-0HG, auxiliary | 13-14, 21-22 | As when off |
| Siemens 5ST3020 and 5ST3020-0HG, fault signal | 13-14, 21-22 | Both change over |
| Schneider iOF, auxiliary | 11-12-14 | As when off |
| Schneider iSD, fault signal | 91-92-94 | 91-94 closed |
| Schneider iOF/SD+OF, SD position | 11-12-14 and 91-92-94 | 91-94 closed |

Sources:

- ABB: [technical catalogue 2CSC400002D0204](https://assets.rs-online.com/v1699301391/Datasheets/a27091375a157fcf67c79216d4cdc257.pdf), pages 11/46 and 4/7;
  [S2C-S6RU instruction sheet GHS2007003P0005](https://library.e.abb.com/public/28db2c27f21540148417dc574d2e663a/S2C-S6RU%20GHS2007003P0005.pdf).
- Siemens: [configuration manual, 10/2015](https://assets.new.siemens.com/siemens/assets/api/uuid:fb03f6c7-c323-4c20-abd5-be2df866a5a1/5s-mcb-configuration-manual.pdf), pages 8, 12, 15 and 116;
  data sheets [5SY8306-8](https://docs.rs-online.com/5be6/A700000013999327.pdf), [5SY6605-7](https://docs.rs-online.com/97d5/A700000007225022.pdf), [5SY6130-7](https://docs.rs-online.com/8308/A700000013975468.pdf).
- Schneider Electric: [iC60N, catalog pages 36 to 38](https://mikrocontroller.net/attachment/588554/ic60.pdf), [electrical auxiliaries, page 50](https://ple.vn/images/virtuemart/datasheet/4842-catalogue.pdf),
  [instruction sheet S1B6065804-06](https://res.cloudinary.com/sonepar-fr/raw/upload/s--rc29gPgY--/v1/documents/1887/S1B6065804.pdf), page 1.

Traps and gaps:

- **The ABB signal contact works the other way round than an overload relay**: 95-96 closes after a trip. The catalog and the sheet of the similar S2C-S6RU agree on that.
  With the breaker on they do not agree: the catalog draws 95-96 closed, the sheet 95-98. Measure it.
- **The Siemens auxiliary switch and fault signal contact have the same marks**, 13-14 and 21-22. A breaker with both is not in the library, because its terminals would not be unique.
- **The Siemens 5SY5 for direct current has a polarity**: minus at 1 and plus at 2, but plus at 3 and minus at 4. It is in the terminal descriptions and the notes, not in the drawing. The 4-pole one is not covered.
- Siemens marks both ends of the neutral N; `N2` in a wire list is our name for the lower one. The data sheet of the 5SY6605-7 adds the numbers 7 and 8.
- The narrow Siemens 5SY 1P+N exists with the neutral on the right and on the left. Only the right one is covered.
- The Schneider marks for 3 and 4 poles come from a wiring example with one drawing for both. No drawing was found for 1P+N and 3P+N.
- Contacts are drawn with the breaker off and not tripped. Contacts that signal a trip are drawn lower, linked to the releases.
- Not in the library: Eaton FAZ, FAZ-NA and its contacts (the data sheets only link to the diagrams), Allen-Bradley 1489-M, 1492-D and 1492-SPM (only
  the marks of the contacts were found, not those of the poles), ABB S 200 U and SU 200 M (no diagram found), shunt trips, undervoltage releases and residual current devices.

## Surge protectors

Read on 22 December 2026. Lines from left to right, then the earth, then the remote contact.

| Type | Lines | Earth | Remote contact | Source, page |
|---|---|---|---|---|
| Phoenix Contact VAL-MS 230/1+1-FM | L1, N | ⏚, ⏚ | 11-12-14 | [2804432](https://assets.rs-online.com/v1700529186/Datasheets/3bec08a5f69396b270ee18f68209d491.pdf), 5 |
| Phoenix Contact VAL-MS 230/3+1 | L1, L2, L3, N | ⏚, ⏚ | None | [2838209](https://docs.rs-online.com/b759/A700000007462479.pdf), 6 |
| Phoenix Contact VAL-MS 320/3+1/FM | L1, L2, L3, N | ⏚, ⏚ | 11-12-14 | [2859181](https://mm.digikey.com/Volume0/opasdata/d220001/medias/docus/1283/2859181.pdf), 7 |
| Phoenix Contact VAL-MS-T1/T2 175/12.5/1+1 | L1, N | ⏚, ⏚ | None | [2800675](https://media.digikey.com/pdf/Data%20Sheets/Phoenix%20Contact%20PDFs/2800675.pdf), 6 |
| Phoenix Contact VAL-MS 60 | L | N/PEN | None | [2868020](https://mm.digikey.com/Volume0/opasdata/d220001/medias/docus/998/2868020.pdf), 6 |
| DEHNguard M TN 275 | L, N | ⏚, PE | None | [952 200](https://portal.segen.co.uk/reseller/docs/952200.pdf), 1 |
| DEHNguard M TNC 275, and FM | L1, L2, L3 | ⏚, PEN | FM: 11-12-14 | [952 300](https://media.hornbach.de/hb/datasheet/as.164407472.pdf), 1 |
| DEHNguard M TNS 275 FM | L1, L2, L3, N | ⏚, PE | 11-12-14 | [952 405](https://www.europa-plc.com/_uploads/europa/952405.pdf), 1 |
| DEHNguard M TT 275, and FM | L1, L2, L3, N | ⏚, PE | FM: 11-12-14 | [952 310](https://res.cloudinary.com/evoleska/image/upload/v1666869037/llxe1leexsscclffdpn6.pdf), 1 |
| Schneider iPRD40r, iPRD65r, 1P+N and 3P+N | N, then the phases without a mark | ⏚ | 11-12-14 | [S1B6065804-06](https://res.cloudinary.com/sonepar-fr/raw/upload/s--rc29gPgY--/v1/documents/1887/S1B6065804.pdf), 1 and 3 |
| Schneider iPRD40r, iPRD65r, 3P and 4P | 1, 2, 3 (, 4) | ⏚ | 11-12-14 | same |

- **Remote contact**: on DEHN 11-12 is closed while all modules are good, and 11-14 closes when one is bad or pulled out
  ([installation instructions 1550](https://static.chipdip.ru/lib/652/DOC028652715.pdf), page 1). On Schneider the wiring example lights a fault lamp through 11-14. Phoenix Contact draws 11-12
  closed and does not say in words what state that is.
- **The circuit differs between types that look alike.** TN types have a varistor from every line to earth. TT and "+1" types have varistors to the neutral, and a spark gap from there to earth.
- The lines are drawn at the top. Phoenix Contact has them at the bottom, and Schneider shows both.
- Fuses for thermal disconnection inside the modules are not drawn. The library has no data on backup fuses.
- `PE2` in a wire list is the terminal with the earth symbol, or the second one of two. The two earth terminals are listed as joined.
- Not in the library: ABB OVR and Allen-Bradley 4983 (their sheets show no terminal marks). The 480 V types were not looked for separately.

## Joined terminals

`JoinedTerminals` lists what one conductor joins inside a device:

| Devices | Joined |
|---|---|
| Terminal blocks | As in the circuit column above |
| Generic terminals, strips and shorting terminals | The two ends of each position |
| Protective earth bar | All positions |
| Power supplies | The + terminals, and the − terminals |
| Generic current transformers, current transducer and switch | The primary conductor, such as P1 and P2 |
| Phoenix Contact and DEHN surge protectors | The two earth terminals, or earth and PEN |

- The wires at one end of a 3 or 4 wire sensor are not listed, although they meet in the sensor: each goes to an input of its own and needs its own number.
