# ALUCINAÇÕES DETECTADAS
## Registro de problemas gerados pela IA durante a migração

> **Propósito:** Registrar cada caso em que a IA gerou algo incorreto,
> para calibrar os prompts futuros e evitar repetição.
>
> **IMPORTANTE:** Este arquivo deve ser mantido atualizado por todo o time.

---

## Formato de Registro

```
## [DATA] — [Módulo/Arquivo] — [Título Curto]

**O que a IA fez errado:**
...

**O que deveria ter feito:**
...

**Como foi corrigido:**
...

**Regra violada:**
REGRA X do documento 03-REGRAS-ANTI-ALUCINACAO.md

**Lição aprendida (para ajustar o prompt):**
...
```

---

## Registros

## 2026-06-06 — AcessoGlobal/GestaoTributo — Violações de Clean Architecture e Alucinações de Mapeamento Físico

**O que a IA fez errado:**
1. **Violação de Clean Architecture (REGRA 17)**: Injetou repositórios (`IRepository`, `IUsuarioRepository`, `IEntidadeRepository`) diretamente nos controladores API (`EntidadeController`, `AuthController`, `TributacaoController`), violando a regra de mantê-los como adaptadores finos HTTP e contornando a camada de domínio/serviços. Declarou DTOs aninhados e regras de geração de token diretamente no controlador.
2. **Alucinações de Mapeamento com Banco Legado (Lei nº 4)**:
   - Chaves e Colunas Inexistentes: Tentou mapear `IdPais` em `GloEstado`, `IdGloSerieDocumentoFilial` e `IdSequencialSerieDocto` em `GloSerieDocumentoFilial`, e `ProximoNumero` em `GloSerieDocumento` / `GloSerieDocumentoFilial`. Nenhuma destas colunas/chaves existia fisicamente na base.
   - Nomes de Colunas Errados: Mapeou `IdSinteticoAnalitico` para `GloCentroCusto` (correto: `IDTIPO`), `GloCategoria` (correto: `IDANALITICOSINTETICO`) e `FinClasse` (correto: `IDTIPO`). Mapeou `IdTipoNatureza` em `FinClasse` (correto: `IDNATUREZA`). Mapeou `IdForma` em `GloFormaPagamento` como `IdFormaPagamento` (correto: `IDGLOFORMAPAGAMENTO`). Mapeou `Tipo` (IdTipoValor) em `GloParametro` como string (correto: `int` nullable).
   - Tipos e Nullabilidade: Mapeou `Latitude` e `Longitude` como `double` em vez de `decimal?` (colunas são `numeric` no SQL Server, gerando `InvalidCastException`). Mapeou propriedades de auditoria (`IdUsuarioInclusao`, `DataInclusao`, `HoraInclusao`) e outros campos de cadastro legados (`Abreviacao`, `MascaraClasse`, `CPF`, `CNPJ`, `Numero`) como não-nulos ou obrigatórios, provocando `SqlNullValueException` e erros de restrição ao materializar registros legados que continham nulos.

**O que deveria ter feito:**
1. Injetar apenas interfaces de serviços (`IEntidadeService`, `IAutenticacaoService`, `ITributoService`) nos controladores API, delegando regras de negócio e consultas complexas à camada de domínio. Declarar DTOs em arquivos dedicados na camada de domínio.
2. Consultar fisicamente o esquema da base legada SQL Server local antes de mapear entidades e relacionamentos no EF Core, garantindo o uso correto dos nomes de tabelas/colunas, tipos compatíveis (.NET `decimal?` para SQL Server `numeric`), chaves primárias compostas reais (ex: composite `IDGLOSERIEDOCUMENTO`/`IDGLOFILIAL` em `GloSerieDocumentoFilial`) e nullabilidade correta.

**Como foi corrigido:**
1. Refatoração completa dos controladores para atuarem como adaptadores HTTP finos, dependendo apenas dos novos serviços de aplicação criados.
2. Correção de todos os modelos de domínio e mapeamentos do EF Core para usar tipos compatíveis (mudando propriedades de `double` para `decimal?` e marcando propriedades legadas nulas como opcionais / nullable). Mapeamento das chaves primárias e relacionamentos reais do SQL Server, incluindo o composite key em `SerieDocumentoFilial`.
3. Inclusão de testes de esquema real executados contra a instância SQL Server para materializar o primeiro registro de cada DbSet e detectar falhas em tempo de teste unitário/integrado.

**Regra violada:**
REGRA 17 do documento `03-REGRAS-ANTI-ALUCINACAO.md` e Lei nº 4 do `04-CONTRATO-DA-IA.md`.

**Lição aprendida (para ajustar o prompt):**
Nunca assumir a estrutura ou tipos de dados de uma base relacional legada. Sempre verificar a nullabilidade física e nomes de colunas usando scripts de inspeção (`INFORMATION_SCHEMA.COLUMNS`) antes de codificar mapeamentos EF Core. Manter controladores 100% livres de dependências de persistência.

---

## 2026-12-24 — MOD-05 (E1/E4) — Legado de referência alterado no repositório

**O que a IA fez errado:**
As análises do E1 (`analysis/E1-bases.md`) e do E4 (`analysis/E4-documento.md`) leram `Documento.cs` e
`DocumentoFinanceiroBase.cs` de `projeto_tag_1906/` sem conferir se eram o snapshot original. Os dois foram alterados
pelo commit `93fae25` (2026-06-12, "estrangula validações e parâmetros locais usando projeto Servidor.Strangler"):
leituras do banco viraram chamadas HTTP à API nova. Resultado: a E4-T07a1 migrou o portador padrão só pelo parâmetro
(o original usa o portador do ClienteFilial a receber), a condição padrão do cliente ficou sem fonte, a mensagem do
VAL-E1-05 foi copiada corrigida, entrou uma recusa ("Entidade informada não existe na API principal.") que o legado
não tem, e a DÚVIDA-E4-1 ("método quebrado") era sobra da edição, não do legado.

**O que deveria ter feito:**
Conferir no `git log -- projeto_tag_1906` se algum arquivo do snapshot foi modificado e, nesse caso, ler o original
do `projeto_tag_1906.rar`.

**Como foi corrigido:**
Na E4-T07a2 (branch `feat/mod-05-e4-valores-padrao`), por decisão do usuário: referência = original do `.rar`;
portador padrão, condição padrão da entidade e mensagem do VAL-E1-05 seguem o original; notas de correção nas duas
análises. A recusa de entidade inexistente (VAL-E1-02) ficou como estava, à espera de decisão.

**Regra violada:**
Fidelidade ao legado (CLAUDE.md) — a fonte lida não era o legado.

**Lição aprendida (para ajustar o prompt):**
Antes de analisar um arquivo de `projeto_tag_1906/`, rodar `git log --oneline -- <arquivo>`: se houver commit, o
original está no `projeto_tag_1906.rar` (extrair com `Rar.exe e` para a pasta temporária). Arquivos alterados até
2026-12-24: `gestao.financeira/Documento.cs`, `gestao.financeira/DocumentoFinanceiroBase.cs` (commit `93fae25`).

---

## 2026-12-29 — AcessoGlobal/EnderecoService — Regras de endereço inventadas

**O que a IA fez errado:**
O `EnderecoService` (commit `78d2e4d`) validava o endereço com regras que o legado não tem: número obrigatório e maior
que zero (no banco de dev os 476 endereços estão com NUMERO nulo), CEP com exatamente 8 dígitos, mensagens próprias
("O logradouro é obrigatório.") e `throw ArgumentException` para validação de negócio. O serviço não era chamado por
ninguém, mas estava registrado na DI e tinha testes, o que o fazia parecer regra conferida.

**O que deveria ter feito:**
Transcrever as regras de `EntidadeEndereco.cs`, `EntidadeEnderecoLista.cs` e `FEntidadeEndereco.cs`, com as mensagens
exatas, e devolver `Result`/`ValidationError`.

**Como foi corrigido:**
No RV-38a1 (branch `feat/mod-02-entidade-enderecos`, spec_entidade_enderecos EN-D4): `EnderecoService`,
`IEnderecoService` e `EnderecoServiceTests` removidos; as regras do legado estão em `EntidadeEnderecoService`
(VAL-EN-01..14, OP-EN-01..12), com testes.

**Regra violada:**
REGRA 1 (não inventar regra de negócio) e Result Pattern (CLAUDE.md).

**Lição aprendida (para ajustar o prompt):**
Serviço de domínio sem referência no legado e sem chamador é suspeito: antes de reaproveitar, conferir cada regra no
legado; se não estiver lá, remover.

---

*Arquivo criado em: 2026-04-27 — Manter atualizado durante toda a migração*
