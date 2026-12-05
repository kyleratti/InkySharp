// auto.py
module internal InkySharp.Driver.DisplayClassifier

open System
open InkySharp.Driver.Display
open InkySharp.Driver.ElectronicPaperDisplay

let private notImplemented<'a> v =
    raise (NotImplementedException(sprintf "Device %A is not supported" v))

let private classifyVariant = function
    // (1, 4, 5)        = InkyPHAT(_eeprom.get_color())
    | Red_pHAT_HighTemp | Black_pHAT | Yellow_pHAT as v -> notImplemented v
    // (10, 11, 12)     = InkyPHAT_SSD1608(_eeprom.get_color())
    | Black_pHAT_SSD1608 | Red_pHAT_SSD1608 | Yellow_pHAT_SSD1608 as v -> notImplemented v
    // (2, 3, 6, 7, 8)  = InkyWHAT(_eeprom.get_color())
    | Yellow_wHAT | Black_wHAT | Red_wHAT | Red_wHAT_HighTemp as v -> notImplemented v
    // 14               = InkyUC8159(resolution=(600, 448))
    | Variant7Color_UC8159 as v -> notImplemented v // this might be the original 5.7"?
    // (15, 16)         = InkyUC8159(resolution=(640, 400)
    | Variant7Color_640x400_UC8159 as v -> notImplemented v
    // (17, 18, 19)     = InkyWHAT_SSD1683((400, 300), _eeprom.get_color())
    | Black_wHAT_SSD1683 | Red_wHAT_SSD1683 | Yellow_wHAT_SSD1683 as v -> notImplemented v
    // 20               = InkyAC073TC1A(resolution=(800, 480))
    | Variant7Color800x480_AC073TC1A as v -> notImplemented v
    // (21, 27)         = InkyEL133UF1(resolution=(1600, 1200))
    | Spectra6_13_3_1600x1200_EL133UF1 | Spectra6_13_3_1600x1200_EL133UF1_AC as v -> notImplemented v
    // (22, 26)         = InkyE673(resolution=(800, 480))
    | Spectra6_7_3_800x480_E673 | Spectra6_7_3_800x480_E673_AC as v ->
        // this is the 7.3" display
        notImplemented v
    // 23               = InkyJD79661(resolution=(250, 122))
    | RedYellow_pHAT_JD79661 as v -> notImplemented v
    // 24               = InkyJD79668(resolution=(400, 300))
    | RedYellow_wHAT_JD79668 as v -> notImplemented v
    // 25               = InkyE640(resolution=(600, 400))
    | Spectra6_4_0_600x400_E640 as v -> notImplemented v
    // 28               = InkySSD2683(resolution=(400, 300))
    | RedYellow_wHAT_SSD2683 as v -> notImplemented v
    | Unknown _ as v -> notImplemented v

let classify (openBus: BusOptions -> IPanelBus) orientation variant : DetectedDisplay =
    let create opts make =
        let bus = opts |> openBus
        try make bus
        with _ ->
            bus.Dispose()
            reraise ()

    match variant with
    | Spectra6_7_3_800x480_E673 | Spectra6_7_3_800x480_E673_AC ->
        create E673Driver.BusOptions (fun bus -> DetectedDisplay.Spectra6 (E673Driver.Create(bus, orientation)))
    | v -> raise (NotImplementedException(sprintf "Display variant %A is not supported yet" v))
