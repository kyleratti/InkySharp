module internal InkySharp.Driver.ElectronicPaperDisplay

open System
open System.Buffers.Binary
open System.Globalization
open System.Text

[<Literal>]
let EepromBytesLength = 29

type DisplayColorMode =
    | Black
    | Red
    | Yellow
    | Color7Color // ??
    | Spectra6 // ??
    | RedYellow // ??

type DisplayVariant =
    /// (1) = Red pHAT (High-Temp)
    | Red_pHAT_HighTemp

    /// (2) = Yellow wHAT
    | Yellow_wHAT

    /// (3) = Black wHAT
    | Black_wHAT

    /// (4) = Black pHAT
    | Black_pHAT

    /// (5) = Yellow pHAT
    | Yellow_pHAT

    /// (6, 8) = Red wHAT
    | Red_wHAT

    /// (7) = Red wHAT (High-Temp)
    | Red_wHAT_HighTemp

    /// (10) = Black pHAT (SSD1608)
    | Black_pHAT_SSD1608

    /// (11) = Red pHAT (SSD1608)
    | Red_pHAT_SSD1608

    /// (12) = Yellow pHAT (SSD1608)
    | Yellow_pHAT_SSD1608

    /// (14) = 7-Colour (UC8159)
    | Variant7Color_UC8159

    /// (15, 16) = 7-Colour 640x400 (UC8159)
    | Variant7Color_640x400_UC8159

    /// (17) = Black wHAT (SSD1683)
    | Black_wHAT_SSD1683

    /// (18) = Red wHAT (SSD1683)
    | Red_wHAT_SSD1683

    /// (19) = Yellow wHAT (SSD1683)
    | Yellow_wHAT_SSD1683

    /// (20) = 7-Colour 800x480 (AC073TC1A)
    | Variant7Color800x480_AC073TC1A

    /// (21) = Spectra 6 13.3 1600 x 1200 (EL133UF1)
    | Spectra6_13_3_1600x1200_EL133UF1

    /// (22) = Spectra 6 7.3 800 x 480 (E673)
    | Spectra6_7_3_800x480_E673

    /// (23) = Red/Yellow pHAT (JD79661)
    | RedYellow_pHAT_JD79661

    /// (24) = Red/Yellow wHAT (JD79668)
    | RedYellow_wHAT_JD79668

    /// (25) = Spectra 6 4.0 600 x 400 (E640)
    | Spectra6_4_0_600x400_E640

    /// (26) = Spectra 6 7.3 800 x 480 (E673) AC
    | Spectra6_7_3_800x480_E673_AC

    /// (27) = Spectra 6 13.3 1600 x 1200 (EL133UF1) AC
    | Spectra6_13_3_1600x1200_EL133UF1_AC

    /// (28) = Red/Yellow wHAT (SSD2683)
    | RedYellow_wHAT_SSD2683

    /// An ID newer than this library knows about (e.g. a board released after this port).
    | Unknown of byte

type ElectronicPaperDisplayType = {
    Width: uint16
    Height: uint16
    Color: DisplayColorMode option
    PcbVariant: float
    DisplayVariant: DisplayVariant option
    WriteTime: DateTimeOffset option
}

let private writeTimeFormats =
    [| "yyyy-MM-dd HH:mm:ss" // str(datetime) when microseconds are 0
       "yyyy-MM-dd HH:mm:ss.FFFFFF" |]

let private parseWriteTime (str: string) =
    match DateTimeOffset.TryParseExact(str.TrimEnd('\000'), writeTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None) with
    | true, dt -> Some dt
    | _ -> None

// Mirrors EPDType.valid_colors in Pimoroni's eeprom.py:
// [None, "black", "red", "yellow", None, "7colour", "spectra6", "red/yellow"]
let private toDisplayColorMode = function
    | 0uy -> None
    | 1uy -> Some DisplayColorMode.Black
    | 2uy -> Some DisplayColorMode.Red
    | 3uy -> Some DisplayColorMode.Yellow
    | 4uy -> None // unused slot in Pimoroni's list
    | 5uy -> Some DisplayColorMode.Color7Color
    | 6uy -> Some DisplayColorMode.Spectra6
    | 7uy -> Some DisplayColorMode.RedYellow
    | _ -> None

let private toDisplayVariant = function
    | 00uy -> None
    | 01uy -> Some Red_pHAT_HighTemp
    | 02uy -> Some Yellow_wHAT
    | 03uy -> Some Black_wHAT
    | 04uy -> Some Black_pHAT
    | 05uy -> Some Yellow_pHAT
    | 06uy -> Some Red_wHAT
    | 07uy -> Some Red_wHAT_HighTemp
    | 08uy -> Some Red_wHAT
    | 09uy -> None
    | 10uy -> Some Black_pHAT_SSD1608
    | 11uy -> Some Red_pHAT_SSD1608
    | 12uy -> Some Yellow_pHAT_SSD1608
    | 13uy -> None
    | 14uy -> Some Variant7Color_UC8159
    | 15uy -> Some Variant7Color_640x400_UC8159
    | 16uy -> Some Variant7Color_640x400_UC8159
    | 17uy -> Some Black_wHAT_SSD1683
    | 18uy -> Some Red_wHAT_SSD1683
    | 19uy -> Some Yellow_wHAT_SSD1683
    | 20uy -> Some Variant7Color800x480_AC073TC1A
    | 21uy -> Some Spectra6_13_3_1600x1200_EL133UF1
    | 22uy -> Some Spectra6_7_3_800x480_E673
    | 23uy -> Some RedYellow_pHAT_JD79661
    | 24uy -> Some RedYellow_wHAT_JD79668
    | 25uy -> Some Spectra6_4_0_600x400_E640
    | 26uy -> Some Spectra6_7_3_800x480_E673_AC
    | 27uy -> Some Spectra6_13_3_1600x1200_EL133UF1_AC
    | 28uy -> Some RedYellow_wHAT_SSD2683
    | x -> Some (Unknown x)

let parseEepromBytes (input: byte array) =
    if Array.length input <> EepromBytesLength then
        invalidArg (nameof input) (sprintf "Invalid EEPROM length (Expected=%d, Actual=%d)" EepromBytesLength (Array.length input))

    let readU16 offset length =
        BinaryPrimitives.ReadUInt16LittleEndian (ReadOnlySpan(input, offset, length))

    let width = readU16 0 2
    let height = readU16 2 2
    let color = input[4] |> toDisplayColorMode
    let pcbVariant = (float input[5]) / 10.0
    let displayVariant = input[6] |> toDisplayVariant
    let writeTimeLength = min (int32 input[7]) 21
    let writeTime =
        Encoding.ASCII.GetString (input, 8, writeTimeLength)
        |> Option.ofObj
        |> Option.filter (not << String.IsNullOrWhiteSpace)
        |> Option.bind parseWriteTime

    { Width = width; Height = height; Color = color; PcbVariant = pcbVariant; DisplayVariant = displayVariant
      WriteTime = writeTime }
