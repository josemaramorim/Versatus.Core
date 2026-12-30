# Spec — Cadastros do papel Cliente no cadastro em grade (PX-17, PX-26..30)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (CG-D1..CG-D3 como propostas)
> **Módulo:** MOD-02 (Acesso Global) · **Pendências:** PX-17 (Portador), PX-26 (Conceito do cliente), PX-27 (Tipo de bem),
> PX-28 (Meio de publicidade), PX-29 (Área de venda), PX-30 (Rota) · **Branch:** `feat/mod-02-cadastros-cliente-grade`
> **Base:** `docs/spec_cadastro_dinamico.md` (componente e padrão do backend) · **Plano:** PX-26 do `tasks.md` (passo 1)

## 1. Por que

O papel Cliente usa estas seis tabelas como FK: o conceito (`GLOCLIENTE`), o tipo de bem (`GLOCLIENTEBEM`), o meio de
publicidade (`GLOCLIENTEEMPRESA`), e a área de venda, as rotas de entrega, venda e cobrança e o portador
(`GLOCLIENTEFILIAL`). Pela Regra 18, os cadastros vêm antes do papel Cliente.

## 2. Legado e banco

| Cadastro | Classe / tela do legado | Rotina | Tabela (PK) | Campos (banco) | Linhas no dev |
|---|---|---|---|---|---|
| Conceito do cliente | `ClienteConceito.cs` + `FClienteConceito` (FBaseCadastro + grade dos tipos de forma de pagamento) | 40 (tela 79) | `GLOCLIENTECONCEITO` (id) e filha `GLOCLIENTECONCEITOTIPOFORMAPAGTO` (conceito, tipo) | `DESCRICAO` varchar(30) NOT NULL, `ATIVO`; filha: `IDTIPOFORMAPAGAMENTO` int NOT NULL | 0 / 0 |
| Tipo de bem | `TipoBem.cs` (FormGrade "Tipo bem") | 161 (136) | `GLOTIPOBEM` (id) | `DESCRICAO` varchar(30) NOT NULL, `ATIVO` | 1 |
| Meio de publicidade | `MeioPublicidade.cs` (FormGrade) | 41 (136) | `GLOMEIOPUBLICIDADE` (id) | `DESCRICAO` varchar(50) NOT NULL, `ATIVO` | 6 |
| Área de venda | `AreaVenda.cs` (FormGrade) | 7 (136) | `GLOAREAVENDA` (id, filial) | `DESCRICAO` varchar(100) NOT NULL, `ATIVO`, `IDGLOCOMISSIONADO` int NULL (FK `GLOCOMISSIONADO` da filial) | 0 |
| Rota | `Rota.cs` (FormGrade) | 38 (136) | `GLOROTA` (id, filial) | `DESCRICAO` varchar(50) NOT NULL, `ATIVO` | 0 |
| Portador | `Portador.cs` (FormGrade) | 39 (136) | `GLOPORTADOR` (id, filial) | `NOME` varchar(50) NOT NULL (título "Descrição"), `ATIVO` | 1 |

Todas têm as colunas de auditoria (usuário, data e hora de inclusão e alteração), preenchidas ao gravar
(`OnBeforeExecutarPersistir`).

**Regras do legado (transcritas):**
- **Comum aos seis:** o campo principal é obrigatório (`FormGrade(..., true)`, coluna NOT NULL); `Ativo` nasce marcado;
  id pelo sequencial (`AutoSequencial`); a exclusão de registro em uso esbarra na FK do banco (mensagem de "em uso" já
  usada nos outros cadastros, `CadastroRegras.MsgEmUso`).
- **Por filial (Área de venda, Rota, Portador):** `Dependencia(DependenciaTipo.Filial)` e `SequencialTipo.Filial`: cada
  filial tem os seus registros; a lista mostra e grava só os da filial logada, e o id é o sequencial da filial.
- **Área de venda:** o comissionado é escolhido pela consulta `IComissionadoConsulta` (opcional).
- **Conceito do cliente:** a grade dos tipos de forma de pagamento (`ColunaGrade(0, "Tipo forma pagamento")`) não aceita
  o mesmo tipo duas vezes — "Este tipo de forma de pagamento já foi informado." (`ValidarItemUnico`) — e as linhas sem
  tipo saem ao gravar (`LimparItensVazios`).

**Regra 19:** o tipo de forma de pagamento é o enumerado `FormaPagtoTipo`; o banco tem 14 valores no pai 121
(122 Dinheiro … 1963 Pix dinâmico, 128 Parcelamento financeira). A lista vem do banco (E7), e o servidor confere o código
ao gravar.

**Regra 21:** nenhuma das seis classes lê parâmetro; entram no manifesto e o total de parâmetros não muda.

## 3. Regra 22 — conferência com o cadastro em grade

| Item da tela do legado | Tipo de bem, Meio de publicidade, Rota, Portador | Área de venda | Conceito do cliente |
|---|---|---|---|
| Lista com campo principal e Ativo, filtros | cabe | cabe | cabe |
| Campo principal obrigatório com tamanho do banco | cabe | cabe | cabe |
| Ativo | cabe | cabe | cabe |
| Registros da filial logada | cabe (só no backend) | cabe (só no backend) | — |
| Comissionado (FK) | — | **E1** `Lookup` (já existe) | — |
| Grade dos tipos de forma de pagamento (tabela filha) | — | — | **E9 nova:** lista de enumerados do banco gravada numa tabela filha |

**Proposta:** os seis no cadastro em grade. Cinco sem extensão nova; o Conceito com uma extensão genérica nova, **E9 —
lista de enumerados**: o campo mostra as opções do banco (E7) para marcar várias, e vai ao servidor como lista de
códigos. O servidor grava uma linha por código na tabela filha. Marcar o mesmo tipo duas vezes não é possível na tela, e
o servidor recusa com a mensagem do legado. Fica dentro do limite da Regra 22: uma extensão só deste cadastro.
**Peço a sua aprovação para fazer os seis no cadastro em grade, com a E9 no Conceito.**

## 4. Backend

Um serviço, um controller e um mapping por cadastro, no padrão do Tipo de contato, com:
- `GET paginado`, `GET {id}`, `GET lookup`, `POST`, `PUT {id}`, `DELETE {id}` em `api/ClienteConceito`, `api/TipoBem`,
  `api/MeioPublicidade`, `api/AreaVenda`, `api/Rota`, `api/Portador`.
- Por filial: a filial vem do contexto (login), nunca do corpo.
- Conceito: o corpo leva `tiposFormaPagamento: number[]`; o servidor confere cada código (Regra 19) e troca as linhas da
  tabela filha na mesma transação.

## 5. Lookup (Regra 20)

- Catálogo: `clienteConceito`, `tipoBem`, `meioPublicidade`, `areaVenda`, `rota`, `portador`, cada um com o cadastro
  (botão Info).
- **Comissionado (exceção registrada, decisão do plano em 2026-12-30):** tipo `comissionado` no catálogo, só busca
  (entidades com o papel Comissionado na filial logada), **sem botão Info** até o papel Comissionado ser migrado (etapa
  2, comuns). Registro a pendência PX-32. O dev não tem nenhum comissionado.

## 6. Decisões para aprovação

- **CG-D1 — Regra 22:** os seis no cadastro em grade, com E1 na Área de venda e a E9 nova no Conceito (§3). A
  alternativa para o Conceito é uma tela própria com a grade dos tipos.
- **CG-D2 — Comissionado da Área de venda:** busca só leitura sem botão Info, com a pendência PX-32 (§5).
- **CG-D3 — Rotas do menu:** as rotas saem do `MenuService.FormatRota`, como nos outros cadastros em grade. O Conceito é
  tela 79 no legado (`FClienteConceito`); a rota dele também vem do menu, apontando para o cadastro em grade.

## 7. Pronto quando

1. Os seis cadastros abrem pelo menu, listam, incluem, alteram e excluem; os três por filial só mostram a filial logada.
2. Testes de unidade das regras (§2) e da E9; testes BancoReal com rollback de cada cadastro, inclusive a tabela filha
   do Conceito e o código do tipo conferido com o `GLOTIPOENUMERADO` (Regra 19).
3. `dotnet build`, `dotnet test`, `npm run build` e `npm test` verdes.
