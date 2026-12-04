namespace Waca.Application.Comum;

/// <summary>Reconhece imagens pelo conteúdo. SVG e outros formatos não são aceitos.</summary>
public static class Imagens
{
    public static string? TipoDe(byte[] c) => c switch
    {
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };
}
