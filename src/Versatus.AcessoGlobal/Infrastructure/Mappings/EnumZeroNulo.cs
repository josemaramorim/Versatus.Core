using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>
/// Enumerado do legado em coluna anulável onde 0 (ou NULL) significa "não informado": lê 0/NULL como null e grava
/// null como 0, como o legado (spec_entidade_dados_gerais DG-D3).
/// </summary>
internal static class EnumZeroNulo
{
    public static ValueConverter<T?, int?> Conversor<T>() where T : struct, Enum =>
        new(
            v => v.HasValue ? Convert.ToInt32(v.Value) : 0,
            v => v == null || v.Value == 0 ? null : (T)Enum.ToObject(typeof(T), v.Value),
            convertsNulls: true);
}
