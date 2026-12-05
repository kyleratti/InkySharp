namespace InkySharp.Driver

[<RequireQualifiedAccess>]
type Rotation = R0 | R90 | R180 | R270

type DisplayOrientation =
    {
        /// Mirror left <-> right
        // (numpy.fliplr). Pimoroni calls this `v_flip`
        MirrorX: bool
        /// Mirror top <-> bottom
        // (numpy.flipud). Pimoroni calls this `h_flip`
        MirrorY: bool
        Rotation: Rotation
    }
    static member Default = { MirrorX = false; MirrorY = false; Rotation = Rotation.R0 }

module internal Orientation =
    let logicalSize (panelW, panelH) = function
        | Rotation.R90 | Rotation.R270 -> panelH, panelW
        | _ -> panelW, panelH

    let toBuffer orientation (logicalW, logicalH) py px =
        let y, x =
            match orientation.Rotation with
            | Rotation.R0 -> py, px
            | Rotation.R90 -> px, logicalW - 1 - py
            | Rotation.R180 -> logicalH - 1 - py, logicalW - 1 - px
            | Rotation.R270 -> logicalH - 1 - px, py
        let y = if orientation.MirrorY then logicalH - 1 - y else y // flipud
        let x = if orientation.MirrorX then logicalW - 1 - x else x // fliplr
        y, x
