using System;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Infrastructure;

/// <summary>CD-D2 (spec_cadastro_dinamico): o SQL Server recusa por FK com o erro 547.</summary>
public sealed class ViolacaoChaveEstrangeiraSqlServer : IViolacaoChaveEstrangeira
{
    public bool Eh(DbUpdateException erro)
    {
        for (Exception? e = erro; e != null; e = e.InnerException)
            if (e is SqlException { Number: 547 })
                return true;
        return false;
    }
}
