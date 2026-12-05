module internal InkySharp.Driver.Eeprom

open System
open System.Device.I2c

let read (device: I2cDevice) =
    let buffer = Array.zeroCreate 29
    device.WriteRead(ReadOnlySpan [| 0uy; 0uy |], Span buffer)
    buffer
