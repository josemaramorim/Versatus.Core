namespace Versatus.AcessoGlobal.Domain.Entities;

// DEC-007: FormaPagtoTipo, CondicaoPagtoTipo, ParcelamentoArredondamento, Disponibilidade,
// VencimentoTipo e ParcelamentoTipo foram movidos para Versatus.SharedKernel.Enums (também
// usados pelo MOD-05 GestaoFinanceira). Os enums abaixo continuam aqui por serem exclusivos
// do Acesso Global.

/// <summary>
/// Origem: Projeto.Geral.Enumerado.EntidadeFisicaJuridica (legado, [TipoEnumerado(1)]) —
/// persistido em GLOENTIDADE.IDFISICAJURIDICA. Corrigido em DEC-007: valores eram 1/2
/// (divergentes do legado, que grava 2/3) — renumerado para bater com o legado.
/// </summary>
public enum EntidadeTipoPessoa
{
    Fisica = 2,
    Juridica = 3
}

// Regra 19 (spec_entidade_dados_gerais §1): os códigos abaixo são os do legado (geral/tipoenumerado.cs), iguais aos do
// GLOTIPOENUMERADO do banco. A trava EnumeradosEntidadeBancoRealTests compara cada um com o banco.

/// <summary>GLOTIPOENUMERADO pai 1146 — GLOENTIDADE.IDINDICADORCONTRIBUINTEICMS.</summary>
public enum IndicadorContribuinteICMS
{
    Contribuinte = 1147,
    Isento = 1148,
    NaoContribuinte = 1149
}

/// <summary>GLOTIPOENUMERADO pai 93 — GLOENTIDADE.IDSTATUSCNPJCPF (o legado grava 0 na inclusão).</summary>
public enum StatusCnpjCpf
{
    Certo = 94,
    Errado = 95,
    NaoInformado = 96
}

/// <summary>GLOTIPOENUMERADO pai 198 — GLOENTIDADEFISICA.IDSEXO (0 = não informado).</summary>
public enum SexoTipo
{
    Masculino = 199,
    Feminino = 200
}

/// <summary>GLOTIPOENUMERADO pai 201 — GLOENTIDADEFISICA.IDESTADOCIVIL (0 = não informado).</summary>
public enum EstadoCivilTipo
{
    Solteiro = 202,
    Casado = 203,
    Desquitado = 204,
    Divorciado = 205,
    Viuvo = 206
}

/// <summary>GLOTIPOENUMERADO pai 191 — GLOENTIDADEJURIDICA.IDREGIMETRIBUTARIO (0 = não informado).</summary>
public enum RegimeTributarioTipo
{
    Simples = 192,
    LucroReal = 193,
    LucroPresumido = 194,
    SimplesSublimite = 844,
    MEI = 2009
}

/// <summary>GLOTIPOENUMERADO pai 89 — GLOENTIDADEJURIDICA.IDENQUADRAMENTO (0 = não informado).</summary>
public enum EnquadramentoTipo
{
    EPP = 90,
    MicroEmpresa = 91,
    Normal = 92,
    MEI = 1087
}

public enum SituacaoClienteSPC
{
    Normal = 892,
    Restricao = 893,
    Negativado = 894
}

public enum TipoImovel
{
    Proprio = 544,
    Aluguel = 545,
    Outros = 546
}

public enum TipoProprietario
{
    TACAgregado = 1645,
    TACIndependente = 1646,
    Outros = 1647
}

public enum TipoTransportador
{
    Nenhum = 1655
}

public enum ParametroValorTipo
{
    Int = 153,
    Numeric = 154,
    String = 155,
    Smallint = 156,
    DateTime = 157,
    Lookup = 233,
    Enumerado = 234,
    Automatico = 374,
    LookupMulti = 1325
}

public enum ParametroTipo
{
    Sistema = 159,
    Filial = 160,
    Perfil = 161,
    Grupo = 350,
    Empresa = 351
}

public enum DiaSemana
{
    Domingo = 164,
    Segunda = 165,
    Terca = 166,
    Quarta = 167,
    Quinta = 168,
    Sexta = 169,
    Sabado = 170
}

public enum DivisaoParcelamentoTipo
{
    Percentual = 603,
    Quantidade = 604
}

/// <summary>GLOTIPOENUMERADO pai 1159. Os parâmetros gravam o nome do valor (ParametroValor.GetEnumerator).</summary>
public enum TipoValidacaoCampo
{
    NaoValidar = 1160,
    Avisar = 1161,
    BloquearSalvar = 1162
}

