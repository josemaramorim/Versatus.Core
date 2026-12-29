# Spec — Cadastro rápido de cidade e bairro a partir do endereço (RV-38a2)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (CR-D1..CR-D3 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** RV-38a2 (tasks.md do MOD-05) · **Data:** 2026-12-29
> **Legado:** `FCadastroBairroCidade.cs` (353 l), botões "+" de `User control/EnderecoEditor.cs` (l. 69–76, 148–268),
> `Cidade.SetBairroPaisDefault` (`Cidade.cs` l. 674), `GlobalUtil.GetMensagemUFExterior` (`GlobalUtil.cs` l. 64)

## 1. Objetivo

No diálogo do endereço do legado, ao lado da Cidade e do Bairro, há um botão "+". Ele abre uma janela pequena para
cadastrar uma cidade nova junto com o primeiro bairro dela, ou só um bairro novo na cidade escolhida. Ao confirmar, o
endereço já vem com a cidade e o bairro novos preenchidos. Esta tarefa leva isso para o diálogo de endereço da Entidade
(RV-38a1, EN-D1).

## 2. Regra 22 (cadastro em grade)

Não cabe no cadastro em grade: não é uma lista de registros, é uma janela de processo (`FBaseProcesso`) que grava dois
cadastros de uma vez e devolve o que gravou para o endereço. Os cadastros de Cidade e de Bairro continuam no cadastro em
grade (PX-20b); esta janela usa as mesmas regras do servidor deles.

## 3. Regras do legado

### 3.1 Botões no diálogo do endereço (`EnderecoEditor`)

| ID | Regra | Mensagem (texto exato) |
| :--- | :--- | :--- |
| OP-CR-01 | "+" da Cidade ("Clicar para cadastrar uma nova cidade") abre a janela no modo **Cidade/bairro** | — |
| OP-CR-02 | "+" do Bairro ("Clicar para cadastrar uma novo bairro") abre no modo **Bairro**; sem cidade no endereço, recusa | "Para cadastrar um novo bairro, deve ser informado a cidade.\r\nCaso cidade e bairro forem novos, então usar o botão para cadastro da nova cidade." |
| OP-CR-03 | Valores iniciais: a cidade e o país do endereço. Sem cidade no endereço, usa a cidade e o país do endereço comercial da filial logada (`RetornarEnderecoComercial`) | — |
| OP-CR-04 | Confirmou: o endereço recebe a cidade nova (o CEP é limpo e recarregado da cidade, como OP-EN-04) e o bairro novo. Cancelou: nada muda | — |

### 3.2 Janela (`FCadastroBairroCidade`)

| ID | Regra | Mensagem (texto exato) |
| :--- | :--- | :--- |
| OP-CR-10 | Título "Cadastro cidade/bairro" (modo Cidade) ou "Cadastro bairro" (modo Bairro). Campos: Cidade (descrição, no modo Cidade; no modo Bairro, a cidade só para leitura), UF, País, CEP, Cód. IBGE, Bairro | — |
| OP-CR-11 | Modo Bairro: UF, País, CEP, Cód. IBGE e Cidade ficam travados (vêm da cidade escolhida) | — |
| OP-CR-12 | Modo Cidade, ao abrir: País e UF vêm de OP-CR-03 (`SetBairroPaisDefault`) | — |
| OP-CR-13 | Ao abrir e ao trocar o país (`SetInfoDefaultBairro`): país igual ao da filial logada → limpa a descrição da cidade e o bairro. País diferente e UF `EX` → o bairro recebe "EXTERIOR" | — |
| OP-CR-14 | Trocar o país também aplica OP-CI-03 da spec da cidade (CEP `00000000`, Cód. IBGE `9999999` e UF `EX` para país de fora) — é o setter do país da cidade | — |
| VAL-CR-01 | Modo Cidade, ao trocar a UF: UF `EX` com o país da filial → informa (não bloqueia) | "O estado (EX) informado NÃO está coerente com o país informado." |
| VAL-CR-02 | Modo Cidade, Bairro vazio (sem espaços nas pontas) → recusa | "Deve ser informado o bairro." |
| VAL-CR-03 | Campos obrigatórios e todas as regras do cadastro de Cidade (VAL-CI-01..09) e de Bairro (VAL-BA-01..04), com as mensagens já migradas | as da spec_cadastro_cidade_bairro |
| OP-CR-15 | Confirmar no modo Cidade grava a cidade e, em seguida, o bairro com a descrição digitada na cidade nova. Modo Bairro grava só o bairro | — |

## 4. Parâmetros (Regra 21)

`FCadastroBairroCidade.cs` e `GlobalUtil.cs` não leem nenhum `Parametros.X` (conferido; entram no manifesto mesmo assim).
Os parâmetros do endereço já estão cobertos no RV-38a1 (PAR-63..65).

## 5. Decisões para aprovação

**CR-D1 — gravar cidade e bairro numa transação só.** No legado, cidade e bairro são gravados um depois do outro, cada
um com sua transação. Se o bairro falhar, a cidade fica gravada sem bairro, e Confirmar de novo regrava a cidade e tenta
o bairro outra vez (`persistirBairro`). Proposta: uma rota só, `POST api/Cidade/com-bairro`, que grava os dois na mesma
transação com as regras dos dois serviços: se o bairro for recusado, a cidade também não fica gravada. Diverge do
legado só no caso de erro, e evita cidade sem bairro.

**CR-D2 — valores iniciais pelo servidor.** O país da filial (OP-CR-03 e OP-CR-13) já é calculado no servidor
(`CidadeService`, `GetEntidadePaisFilialLogado`). Proposta: `GET api/Cidade/cadastro-rapido?idCidade=` devolve o
país, a UF e a cidade iniciais, se o país é o da filial, e o bairro "EXTERIOR" quando for o caso. A tela não repete a
regra.

**CR-D3 — onde ficam os botões.** Proposta: um botão "+" ao lado do Lookup de Cidade e outro ao lado do de Bairro, no
diálogo do endereço, com os tooltips do legado. O botão Info do Lookup continua abrindo o cadastro em grade.

## 6. Tela

- Diálogo "Cadastro cidade/bairro" / "Cadastro bairro": Cidade (texto, no modo Cidade; só leitura no modo Bairro), UF
  (Lookup `estado`), País (Lookup `pais`), CEP (máscara 99999-999), Cód. IBGE, Bairro. Botões Confirmar e Sair.
- Os erros do servidor aparecem no diálogo, como no cadastro em grade.

## 7. Testes

- Unidade (servidor): OP-CR-03, 12, 13 (os três casos de país), VAL-CR-01, 02, OP-CR-15 nos dois modos, CR-D1 (bairro
  recusado não deixa a cidade gravada), e as regras de Cidade e Bairro valendo pela rota nova.
- BancoReal (rollback): cidade com bairro gravada e desfeita; recusa de cidade repetida (VAL-CI-06) pela rota nova.
- Front: OP-CR-02 (sem cidade), VAL-CR-02, OP-CR-04 (endereço recebe cidade e bairro), modo Bairro com os campos
  travados.
