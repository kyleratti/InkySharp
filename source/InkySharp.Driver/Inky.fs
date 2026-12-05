module InkySharp.Driver.Inky

open System
open System.Device.I2c
open InkySharp.Driver.ElectronicPaperDisplay

[<CompiledName "DetectWith">]
let detectWith (orientation: DisplayOrientation) : DetectedDisplay =
    let eeprom =
        use i2c = I2cDevice.Create (I2cConnectionSettings(busId = 1, deviceAddress = 0x50))
        i2c
        |> Eeprom.read
        |> parseEepromBytes

    match eeprom.DisplayVariant with
    | None -> invalidOp "No display variant in EEPROM."
    | Some (Unknown id) ->
        raise (NotSupportedException(sprintf "Unknown display variant ID %d in EEPROM; this display is not supported." id))
    | Some v -> v |> DisplayClassifier.classify SpiPanelBus.Open orientation

[<CompiledName "Detect">]
let detect () =
    DisplayOrientation.Default |> detectWith
