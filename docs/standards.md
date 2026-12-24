# UL 508A, NFPA 79 and IEC 60204-1

[All documentation](README.md)

A project can be compared with a small part of UL 508A, NFPA 79 and IEC 60204-1: wire colors, wire sizes and wire marks. Nothing is compared until you choose a standard.

> **No finding is not compliance.** The authors of the library did not have the standards themselves. The requirements come from public documents that quote them, partly from
> older editions. Each finding names its clause and that document. Compare it with the edition that applies to you before you rely on it.

```csharp
project.SetStandards([WiringStandards.Ul508A, WiringStandards.Nfpa79]);   // or Iec60204
project.SetColors(WiringStandards.Nfpa79.Colors!);                        // takes over its wire colors
project.SetPart(fuse.Key, project.Index.PartOf(fuse) with { RatedCurrent = 6 });   // amperes

foreach (var issue in ProjectChecks.Run(project).Where(i => i.Reference is not null))
    Console.WriteLine($"{issue.Message}  {issue.Source}");
```

IEC 60204-1, EN 60204-1 in Europe, is for machines outside North America. It wants other neutral colors than UL 508A and NFPA 79, and its sizes are in mm², so a project
cannot meet it and one of those in every point.

In the Panel Wiring app, choose them on the **Project** page and enter currents on the **Parts** page.

## What you have to enter

- The **circuit type** of each wire. Without one it is not checked.
- Wire sizes in **AWG or kcmil** for UL 508A and NFPA 79, and in **mm²** for IEC 60204-1. The other unit is reported as not checked, because the library does not convert sizes.
- `RatedCurrent`: the rating or setting of a fuse or breaker, and the full-load current of a motor, compressor or heater. Without it, the checks that need it are left out.

Three circuit types matter here. `DcGrounded` is the side of a DC circuit that is connected to ground. `ExternallyPoweredDc` and `ExternallyPoweredNeutral` stay live when the
panel's disconnect is off, as does `ExternallyPowered`. The library cannot see whether you ground a 0 V wire, so choose `DcGrounded` for it yourself.

## UL 508A and NFPA 79: colors

| Circuit | UL 508A | NFPA 79 |
|---|---|---|
| Protective earth | Green, green-yellow | Green, green-yellow |
| Neutral | White, grey | White, grey (13.2.3.1) |
| Power | Black | Black (13.2.4.3) |
| AC control | Red; black at line voltage | Red (13.2.4.3) |
| DC control | Blue | Blue (13.2.4.3) |
| Grounded DC | White with blue stripe | White with blue stripe (13.2.3.2) |
| Externally powered, AC | Orange, yellow | Orange, for this only (13.2.4.1) |
| Externally powered, DC | Orange, yellow | Orange with blue stripe, for this only (13.2.4.1) |
| Externally powered, grounded | White with orange stripe | White with orange stripe (13.2.3.2) |

UL 508A: clauses 17.3, 66.5 and 66.9.1. Clause 66 is for panels of industrial machinery. NFPA 79 lets other colors identify power and control wires (13.2.4.4), so those are
warnings and not errors. Three white stripes for a neutral, and white with a yellow stripe, are right in the sources but not in the library's list of colors.

## UL 508A and NFPA 79: sizes, currents and marks

| Check | UL 508A | NFPA 79 |
|---|---|---|
| Power wires are 14 AWG or larger | 29.6, 66.5.4 | 12.6.1 |
| 16 AWG up to 8 A and 18 AWG up to 5 A for a motor (5.6 A for other loads), under conditions | Table 66.2 | 12.6.1.1, 12.6.1.2 |
| Control wires are 18 AWG or larger, except at electronic inputs and outputs | 66.9.2, table 38.1 | 12.6.2 to 12.6.4 |
| Wires to a motor or heater carry 125% of its current | 66.5.5, table 28.1 | 12.5, table 12.5.1 |
| Control wires behind a fuse or breaker match its rating | 38.2 | 7.2.4.2.1 |
| Grounding wires are 16 AWG or larger | | Table 8.2.2.4 |
| Control voltage is at most 120 V AC or 250 V DC | | 9.1.2.1, 9.1.2.2 |
| Wires have a number | 66.5.2, power only | 13.2.1.1 |

- Wires are followed as far as the next device: from a fuse to the first contact, and from a motor back to its contactor or drive. Check yourself what lies beyond.
- The load side of a breaker or fuse is taken to be its lower end: 2, 4, 6 and 8.
- Between the values for 60 °C and 75 °C terminals the finding is a note, because only the data of the devices at both ends can decide it.
- 125% is taken of one load. A wire that feeds several has to carry more, and that is not worked out.

**Not checked** are the short-circuit current rating, disconnecting means, branch circuit protection, the size of grounding conductors against the fuse ahead of them, spacings,
corrections for temperature and bundled wires, component approvals, markings and documentation. A note in the list of findings says so every time.

## IEC 60204-1

| Circuit | Color | Clause |
|---|---|---|
| Protective earth | Green-yellow, and for nothing else | 13.2.2 |
| Neutral | Blue, preferably light blue | 13.2.3 |
| Power | Black | 13.2.4 |
| AC control | Red | 13.2.4 |
| DC control, grounded DC | Blue | 13.2.4 |
| Externally powered ("excepted circuits") | Orange | 13.2.4 |

The colors of 13.2.4 are recommendations, so others are warnings. The library has one blue for blue and light blue. Its sources give no color for the grounded side of a DC circuit
or for an externally powered neutral; the check takes blue, and also black for grounded DC power and orange for the neutral.

| Check | Clause |
|---|---|
| Inside the enclosure, power wires are 0.75 mm² or larger, and control and all other wires 0.2 mm² or larger | 12.2, table 5 |
| Wires to a motor or heater carry its current. There is no 125% here | 12.4, table 6 |
| Control wires behind a fuse or breaker carry its rating | 7.2.4, table 6 |
| A protective conductor is as large as the line conductors up to 16 mm², 16 mm² up to 35 mm², and half of them above | 8.2.2, table 1 |
| Only one protective conductor goes to one terminal. Terminal blocks are left out | 13.1.1 (IDEC gives no number for it) |
| Control voltage is preferably at most 230 V AC at 50 Hz, 277 V AC at 60 Hz and 220 V DC | 9.1.2 |
| Blue is not used for other wires when only its color identifies the neutral | 13.2.3 |
| Wires have a number, unless green-yellow or blue identifies them | 13.2.1 |

- Table 6 is for PVC insulated copper at 40 °C, in three-phase circuits. The check uses its values for single wires in a wiring duct. Above them, up to the most it gives for wires laid openly, the
  finding is a warning.
- **A panel often needs larger wires than this check asks for.** At 45 °C a wire carries 0.91 of the table, and with four loaded circuits in one duct 0.65, or 0.57 for pairs of control wires up to 0.5 mm². These corrections are not worked out.
- Sizes that the source leaves out, such as 0.34 mm² or 150 mm², are reported as not checked against the current.
- A protective conductor is compared with the wires at the device it goes to. Between two devices, such as a drive and its motor, the one that needs less decides. Smaller ones can be right by
  calculation, so the finding is a warning. One that goes only to terminal blocks, such as the panel's incoming one, is not compared: size it by the incoming line conductors.
- Neither is it checked whether several other wires share a terminal. That is right only at terminals made for it.
- Outside the enclosure larger sizes apply: 1.0 mm² for a single flexible wire and 1.5 mm² for a solid or stranded one. The library does not know which wires leave the enclosure.

**Not checked** are the short-circuit current rating, disconnecting means, the protection of power circuits and motors, transformers for control circuits, corrections for temperature and
bundled wires, voltage drop, stop and safety functions, EMC, markings, documentation and testing.

The standard names national differences. For the USA they include green for protective conductors, white or grey for neutrals, and at most 120 V for AC control.

## Editions and sources

| Document | Used for |
|---|---|
| Siemens, *A Guide for Practical Use*, reference manual A5E02118900A, 08/2014, pages 144 and 222 to 234. It is based on UL 508A of February 2010 and NFPA 79 of 2012 | All of UL 508A; NFPA 79 where no newer text was found |
| UL, *Summary of Requirements*, August 17, 2018, for the third edition of UL 508A of April 24, 2018 | Shows that table 66.2 is still there. It also lists changes that are not checked |
| NFPA 79 first revisions for the 2021 edition, 2019, page 45 | Table 12.5.1. 14 and 12 AWG at 60 °C went from 20 and 25 A to 15 and 20 A |
| NFPA 79 public inputs for the 2024 edition, 2022, pages 126 and 130 | 13.2.3.1 and 13.2.4.3 as in the 2021 edition. Proposals for blue neutrals and for brown, purple and yellow power wires were turned down |
| NFPA 79 first revisions for the 2024 edition, 2022, pages 51, 67 and 87 | 7.2.4.2, 8.2.2.4 and 13.2.3.2 |
| NFPA 79 second revisions for the 2024 edition, 2023, pages 21, 23 and 26 | 12.6.1.1, 12.6.1.2 and 13.2.4.1 |

| IEC, publisher's preview of IEC 60204-1:2016, edition 6.0 | The clause numbers, and the national differences |
| Siemens, *Control Panels compliant with IEC Standards and European Directives*, reference manual A5E38284819002A/RS-AB/002, 10/2017, pages 140, 148, 153, 161, 163 and 189 to 192. It follows edition 6.0 | IEC 60204-1: colors, marks, tables 1 and 6 |
| IDEC, web page *IEC 60204-1: 2016*, read on December 22, 2026 | IEC 60204-1: table 5, control voltages, one protective conductor to a terminal |
| GT Engineering, web page on amendment 1 of 2021, read on December 22, 2026 | Shows that the amendment, to 4.4.2, 8.2.1 and 8.2.2, changes none of these figures |

EN 60204-1 also has an amendment A1 of 2025, which was not looked at.

The NFPA documents are reports of its committee, not the published standard. The 2024 revision takes out the clause under which 18, 16 and 14 AWG control wires counted as
protected by 20 A. Older guides still give it.

## Your own standard

Make a `WiringStandard` from your copy of a standard, or for the rules of your shop:

```csharp
var shop = new WiringStandard("shop", "Shop rules", "2026", index =>
    from net in index.Nets
    from w in net.Wires
    where w.Wire.Size is null
    select new ProjectIssue(IssueSeverity.Warning, "Shop rules", $"Wire {w.Wire.Number} has no size.", w.Sheet.Id, [w.Wire.Id])
        { Reference = new StandardReference("Shop rules", "2026", "4.2") });
project.SetStandards([WiringStandards.Nfpa79, shop]);
```

A project file should store the `Id` of each standard. `WiringStandards.Find` returns the built-in ones.
