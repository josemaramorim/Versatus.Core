# Spec — Papel Cliente da Entidade, parte 4: Cliente SPC (lançamentos no SPC)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-31 (CL4-D1..CL4-D6 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papel Cliente, parte 4 (etapa 2 da Entidade) · **Data:** 2026-12-31
> **Legado:** `servidor/objeto de negócio/acesso.global/ClienteSPC.cs` (406 l: `Validate` l. 68–78,
> `OnBeforeExecutarPersistir` l. 83–94, `AtualizarSituacaoCliente` l. 108–118, `GetSituacaoClienteSPC` l. 123–132,
> `SetarDefault` l. 137–152); `cliente/.../aplicativo.acesso.global/FClienteSPC.cs` (328 l) e `FClienteSPC.Designer.cs`;
> `servidor.factory/AcessoGlobalFactory.cs` (`ValidarDataBloqueio` l. 1372–1412); `Cliente.cs` (`ExecutarExcluir`
> l. 353–386). Resolve também o **RV-61**.

## 1. Objetivo

No legado, o SPC **não** fica na tela da Entidade (decisão CL2-D1). É uma rotina própria, **"Cliente SPC"**
(`GLOROTINA` 162, objeto `FClienteSpc`): o usuário escolhe um cliente, vê o histórico de lançamentos e grava um
lançamento novo (Registro, Consulta ou Baixa). Cada lançamento muda a **situação SPC** do cliente
(`GLOCLIENTE.SITUACAOCLIENTESPC`). Na baixa, também pode trocar o **conceito** do cliente. Não há alteração nem
exclusão de lançamentos: a tela só inclui.

**Regra 18:** as FKs são o cliente (cadastro da Entidade, pronto), o conceito do cliente (`GLOCLIENTECONCEITO`,
cadastro em grade pronto, PX-32) e o usuário (`GLOUSUARIO`, vem do login, exceção PX-10). Nenhum cadastro novo antes.
**Regra 19:** três enumerados, conferidos no legado e no banco, com os mesmos códigos:
- Tipo (`TipoLancamentoSpc`, grupo 565): 566 Registro, 567 Consulta, 568 Baixa.
- Meio (`FormaLancamentoSpc`, grupo 569): 570 Manual, 571 Arquivo. O snapshot nunca grava 571 (não há importação de
  arquivo), e a tela mostra o meio só para leitura.
- Situação do cliente (`SituacaoClienteSPC`, grupo 891): 892 Normal, 893 Com restrição, 894 Negativado. Já mapeado.
**Regra 20:** cliente e conceito usam o `Lookup`. O cliente precisa de um tipo novo `cliente` no catálogo (só
clientes), com botão Info para a Entidade. O conceito usa o `clienteConceito`, que já existe.
**Regra 21:** `ClienteSPC.cs` lê dois parâmetros:
- `ConceitoBaixadoClienteSPC` (Lookup de conceito, nível Empresa; sem valor no dev): o conceito sugerido na baixa.
- `DiasBloqueioDocumentos` (Int, nível Empresa; sem valor no dev), pela `ValidarDataBloqueio`. Ele já é usado pelo
  Documento financeiro (E4, `DataBloqueio.cs`), mas não está na matriz, porque é lido na `AcessoGlobalFactory.cs`,
  que não está no manifesto (CL4-D4).
Os dois entram no manifesto, no inventário e na matriz, com teste para cada valor. O teto de lacunas não sobe.
**Regra 22:** não se aplica. É uma rotina de processo (lista + lançamento), não um cadastro.

## 2. Banco (banco de dev)

`GLOCLIENTESPC`: `IDGLOCLIENTESPC` int (PK, sequencial `AutoSequencial`), `IDGLOCLIENTE` int, `IDTIPOSPC` int,
`IDMEIO` int, `DATA` datetime, `OBSERVACAO` text (nula), `IDGLOUSUARIO` int, `RESTRICAO` smallint,
`DATAINCLUSAO` datetime (nula), `HORAINCLUSAO` datetime (nula). FKs para `GLOCLIENTE`, `GLOUSUARIO` e duas para
`GLOTIPOENUMERADO` (tipo e meio). A tabela está **vazia** no dev, e os 383 clientes estão com a situação 892 (Normal).
Nenhum SQL novo.

## 3. Regras do legado

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-SPC-01 | Ir sem cliente escolhido | "Deve ser informado um cliente" | `FClienteSPC.Filtrar` l. 203–207 (idioma item 1) |
| VAL-SPC-02 | A data do lançamento passa pela trava de data antiga (`ValidarDataBloqueio("movimento", Data)`): data mínima (hoje − 214 anos), parâmetro acima de 7.300 dias, data anterior a hoje − dias (padrão 365) | "Erro cliente SPC :\r\n" + a mensagem da trava | `ClienteSPC.Validate` l. 72–77; `AcessoGlobalFactory` l. 1372–1412 |
| VAL-SPC-03 | O tipo é obrigatório (coluna NOT NULL; a tela não tem tipo padrão) | — (erro do banco) | `FClienteSPC.PersistirClienteSpc` l. 191 |
| OP-SPC-01 | Lançamento novo: data = data do sistema (só leitura na tela), meio = Manual (só leitura), restrição = não | — | construtor l. 38–43; Designer (`dateEditData`, `comboBoxMeio` ReadOnly) |
| OP-SPC-02 | Trocar o tipo zera a restrição. Se o tipo não é Baixa, zera o conceito. Na Baixa, o conceito sugerido é o do parâmetro `ConceitoBaixadoClienteSPC`; sem valor, o conceito atual do cliente | — | `SetarDefault` l. 137–152 |
| OP-SPC-03 | A tela mostra "Possui restrição financeira" só na Consulta e o Conceito só na Baixa; no Registro, nenhum dos dois | — | `LigarControlesTipoSPC` l. 273–291 |
| OP-SPC-04 | Ao gravar: usuário = o logado; data e hora de inclusão = agora | — | `OnBeforeExecutarPersistir` l. 83–94 |
| OP-SPC-05 | Na mesma transação, muda a situação do cliente: Registro → Negativado (894); Consulta com restrição → Com restrição (893); qualquer outro caso (Consulta sem restrição, Baixa) → Normal (892). Na Baixa com conceito, o conceito do cliente passa a ser esse | — | `AtualizarSituacaoCliente` l. 108–118; `GetSituacaoClienteSPC` l. 123–132 |
| OP-SPC-06 | Histórico: os lançamentos do cliente, da data mais nova para a mais velha, com Tipo, Data, Meio, Observação e Usuário ("código - nome") | — | `Filtrar` l. 215–229; classe `ClienteSel` |
| OP-SPC-07 | Ir: trava o cliente, mostra o conceito atual (só leitura) e abre o lançamento novo. Confirmar grava e limpa a tela. Cancelar limpa a tela | — | `Filtrar`, `SetBinder`, `LimparTela` |
| OP-SPC-08 | Excluir o cliente exclui só as linhas de filial e de empresa. Os lançamentos SPC **não** são excluídos: com SPC gravado, a exclusão falha na FK do banco (o RV-61) | — (erro do banco) | `Cliente.ExecutarExcluir` l. 353–386 |

## 4. Decisões para aprovação

- **CL4-D1 — Tela própria no menu, como no legado.** Página "Cliente SPC" no Acesso Global, na rotina 162 que já está
  no menu, no Padrão C (processo): cliente + Ir; conceito atual; grade do histórico (só leitura); quadro do lançamento
  novo com Tipo, Data, Meio, Restrição, Conceito e Observação; botões Confirmar e Cancelar.
- **CL4-D2 — O servidor decide a data, o meio, o usuário e as datas de inclusão** (OP-SPC-01 e 04). O que vier da tela
  nesses campos é ignorado, porque na tela do legado eles são só leitura. A restrição só vale na Consulta e o conceito
  só na Baixa (OP-SPC-02), também no servidor.
- **CL4-D3 — Mensagem nova para o tipo não informado:** "Deve ser informado o tipo do lançamento." No legado, faltar o
  tipo dava erro de banco. É o mesmo critério da parte 2 (CL2-D3). O conceito da Baixa, quando informado, precisa
  existir: "O campo Conceito informado não está cadastrado." (a mensagem padrão `CadastroRegras.MsgNaoCadastrado`,
  já usada nos cadastros).
- **CL4-D4 — `DiasBloqueioDocumentos` entra na matriz por este arquivo.** A trava de data (`DataBloqueio`) sai da
  Gestão Financeira e vai para o `Versatus.Framework`, para o Acesso Global usar a mesma regra, sem cópia. A Gestão
  Financeira continua chamando a mesma função. O parâmetro entra na matriz como coberto, com os testes do E4 e os
  novos.
- **CL4-D5 — RV-61: tirar o papel Cliente com SPC gravado é recusado, com mensagem.** O legado também não apaga o
  histórico do SPC: a exclusão falha no banco (OP-SPC-08). Proponho recusar antes, com a mensagem nova "O cliente
  possui lançamentos no SPC e não pode ser excluído.", sem apagar os lançamentos. A alternativa seria apagar o
  histórico junto, que o legado não faz.
- **CL4-D6 — Hora de inclusão com a data do dia.** A `HORAINCLUSAO` grava data e hora de agora, como as outras tabelas
  do cliente no sistema novo (parte 1). Como na hora de cobrança (RV-60), não há linha no dev para conferir a data que
  o legado usa: fica registrado como novo RV.

## 5. Tela

- Rota pelo menu (rotina 162, objeto `FClienteSpc`), registrada no `AppShell`.
- Cliente: `<Lookup tipo="cliente">` + botão "Ir" (VAL-SPC-01). Depois do Ir, o cliente fica travado até Confirmar ou
  Cancelar.
- Conceito atual: só leitura, com a descrição do conceito.
- Histórico: grade só leitura (OP-SPC-06), com a mensagem "Nenhum lançamento no SPC." quando vazia.
- Lançamento novo: Tipo (obrigatório, lista do banco, grupo 565), Data (só leitura, hoje), Meio (só leitura, Manual),
  "Possui restrição financeira" (só na Consulta), Conceito (`<Lookup tipo="clienteConceito">`, só na Baixa, já com o
  sugerido pelo servidor), Observação (texto livre).
- Trocar o tipo pede ao servidor o conceito sugerido (OP-SPC-02).
- Confirmar mostra o aviso de gravação, como nos cadastros, e limpa a tela (OP-SPC-07).

## 6. Servidor

- Entidade `ClienteSpc` + mapping Fluent API de `GLOCLIENTESPC` (nomes e tipos do banco; `RESTRICAO` smallint).
- `ClienteSpcService` com:
  - `ObterAsync(idCliente)`: conceito atual, situação e histórico (OP-SPC-06), com o nome do usuário.
  - `SugerirAsync(idCliente, tipo)`: os valores padrão do lançamento novo (OP-SPC-01 e 02).
  - `IncluirAsync(dto)`: VAL-SPC-02/03 e CL4-D3, OP-SPC-04 e 05, numa transação, com o id do `IGeradorSequencial`.
- `ClienteSpcController` (`api/ClienteSpc`): `GET {idCliente}`, `GET {idCliente}/sugestao?tipo=`, `POST`.
- `GET api/Cliente/lookup` para o tipo `cliente` do catálogo (clientes com o nome da entidade).
- RV-61: a exclusão do papel Cliente (`EntidadeClienteService.ExcluirAsync`) confere antes os lançamentos (CL4-D5).
- Regra 21: `ClienteSPC.cs`, `FClienteSPC.cs` e a `AcessoGlobalFactory` (só pela trava de data, CL4-D4) no
  manifesto; inventário e matriz atualizados.

## 6a. Notas da implementação

- **Trecho de arquivo no manifesto (Regra 21).** A `AcessoGlobalFactory.cs` lê sete parâmetros; só a trava de data
  (l. 1372–1412) está migrada. Para não trazer os outros seis como lacunas, o manifesto passou a aceitar
  `arquivo|inicio-fim`, no `extrair.py` e na trava `ParametrosConferidosTests`. A factory entra só com esse trecho.
  Resultado: 67 parâmetros, cobertos 23 (PAR-66 `ConceitoBaixadoClienteSPC` e PAR-67 `DiasBloqueioDocumentos`),
  lacunas 44 (o teto não mudou).
- **A exclusão é travada nos três caminhos** (CL4-D5): tirar o papel na Entidade, excluir a Entidade e excluir o
  cliente pela rota `api/Cliente`.
- **Lookup `cliente`:** rota `GET api/Cliente/lookup?texto=`, como os cadastros em grade: o código exato acha também o
  inativo; a busca por texto, só os ativos (cliente e entidade), as 50 primeiras pelo nome.
- **O dev não tem nenhum conceito de cliente.** O teste no banco cria um conceito dentro da transação, que é desfeita.
- **RV-64** registra a CL4-D6 (hora de inclusão).

## 7. Testes

- Unidade (SQLite): uma por regra — VAL-SPC-02 (as três mensagens e o padrão de 365 dias, para cada valor do
  parâmetro: sem valor, 0, 30, 7.301), VAL-SPC-03, OP-SPC-01..05 (as três situações e a troca do conceito na Baixa),
  OP-SPC-06 (ordem e usuário), CL4-D2 (campos ignorados), CL4-D3, CL4-D5. `ConceitoBaixadoClienteSPC` com e sem
  valor.
- Banco de dev, com rollback: mapeamento das colunas de `GLOCLIENTESPC`, os grupos 565/569/891, e um lançamento real
  de Registro seguido de Baixa num cliente, conferindo a situação e o conceito.
- Front (Vitest): visibilidade dos campos por tipo (OP-SPC-03), VAL-SPC-01, conversões para o servidor, e a trava do
  `Lookup` (`tipo="cliente"` e `tipo="clienteConceito"`).
