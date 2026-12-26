namespace Sonatique.PlantUml.Styling;

/// <summary>
///     A color with 8 bits per channel and straight (not premultiplied) alpha.
/// </summary>
/// <param name="R">The red channel.</param>
/// <param name="G">The green channel.</param>
/// <param name="B">The blue channel.</param>
/// <param name="A">The opacity; 255 is opaque.</param>
internal readonly record struct Rgba32(byte R, byte G, byte B, byte A);
