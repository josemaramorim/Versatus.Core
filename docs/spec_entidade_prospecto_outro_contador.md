# Spec — Papéis Prospecto, Outro e Contador da Entidade

> **Versão:** 1.0 — aprovada pelo usuário em 2027-01-02 (PC-D1..PC-D6 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papéis comuns da Entidade, tarefa 1 de 5 (etapa 2 da Entidade)
> **Data:** 2027-01-01
> **Legado:** `servidor/objeto de negócio/acesso.global/Prospecto.cs` (292 l: `OnBeforeExecutarPersistir` l. 59–75,
> `IdCategoria` l. 100–115), `EntidadeOutro.cs` (297 l: l. 63–79, l. 104–119), `Contador.cs` (341 l:
> `OnBeforeExecutarPersistir` l. 68–89, `CpfContador` l. 195–216); `servidor.factory/AcessoGlobalFactory.cs`
> (`ValidacaoCpfCnpj` l. 886–897); `cliente/.../aplicativo.acesso.global/FEntidade.cs` (abas `TabPageOutro` l. 12555,
> `TabPageProspecto` l. 12881, `TabPageContador` l. 13180; `BeforeAction` l. 15708–15717 e l. 15751–15756;
> `binderControlContador_AfterBizObjectUpdate` l. 16680–16697; `SetInfoContador` l. 17060–17076;
> `AtivarTabOutro/Prospecto/Contador` l. 18577–18608; `LigarControlesContador` l. 18778–18784;
> `SetStateBinderContador` l. 18813–18832); `ObjetoNegocio/VerificaEntidade.cs` (`EmitirMsgCpfCnpjInvalido` l. 28–45).

## 1. Objetivo

Plano aprovado pelo usuário em 2027-01-01 para os papéis comuns, em cinco tarefas: (1) Prospecto, Outro e Contador;
(2) Intermediador comercial e Agência; (3) Tipo de comissão e Comissionado; (4) Instituição financeira;
(5) Transportadora. Aluno e Professor ficam para o módulo Educacional.

Esta é a tarefa 1. Hoje, no sistema novo, marcar Prospecto, Outro ou Contador grava só o indicador na `GLOENTIDADE`
(`PROSPECTO`, `OUTRO`, `CONTADOR`). A linha da tabela do papel não é criada e a aba mostra o aviso "em migração". No
legado, marcar o papel e gravar sempre cria essa linha, com o id da entidade.

**Regra 18:** as FKs são a categoria (`GLOCATEGORIA`, cadastro pronto; só Prospecto e Outro) e o usuário de inclusão e
alteração (`GLOUSUARIO`, vem do login, exceção PX-10). Nenhum cadastro novo antes.
**Regra 19:** não há enumerado.
**Regra 20:** a categoria usa o `Lookup` tipo `categoria`, com botão Info.
**Regra 21:** só o Contador lê parâmetro: `AceitaCnpjCpfInvalido` (PAR-03), já conferido no manifesto e na matriz PAR
pelo CPF do contato e do sócio. Entra o trecho novo (`Contador.cs`, l. 195–216) no manifesto, coberto por teste dos
dois valores. O teto de lacunas não sobe (44).
**Regra 22:** não são cadastros: são papéis dentro da tela da Entidade, como o Representante.

## 2. Banco (banco de dev)

As três tabelas estão vazias, e nenhuma entidade tem os indicadores ligados. O id de cada uma é o da entidade (sem
linha na `GLOSEQUENCIAL`).

| Tabela | Colunas | Observação |
|---|---|---|
| `GLOPROSPECTO` | IDGLOPROSPECTO int NN, IDGLOCATEGORIA int, ATIVO smallint NN, auditoria | sem tabela que aponte para ela |
| `GLOENTIDADEOUTRO` | IDGLOENTIDADEOUTRO int NN, IDGLOCATEGORIA int, ATIVO smallint NN, auditoria | sem tabela que aponte para ela |
| `GLOCONTADOR` | IDGLOCONTADOR int NN, **CRC varchar(15) NN**, ATIVO smallint NN, NOMECONTADOR varchar(50), CPFCONTADOR varchar(14), auditoria | `GLOFILIAL.IDGLOCONTADOR` aponta para ela |

Auditoria = IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO, IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO
(todas anuláveis). Não precisa de SQL novo.

## 3. Regras do legado

**Prospecto e Outro** (as duas classes são iguais, só muda a tabela)
- **VAL-PO-01 (categoria analítica):** o setter `IdCategoria` chama `SetInfoTipoEntidade.ValidarCategoria`, a mesma
  regra do cliente e do representante: categoria que não existe → recusa; sintética → "Categoria deve ser do tipo
  'analítico'.".
- **OP-PO-01 (inclusão):** marcar e gravar cria a linha com o id da entidade, Ativo = 1, a categoria e a auditoria de
  inclusão.
- **OP-PO-02 (alteração):** gravar de novo atualiza categoria e Ativo, com a auditoria de alteração.
- **OP-PO-03 (desmarcar):** exclui a linha. Nenhuma tabela aponta para elas.
- **UI-PO-01:** a aba tem Categoria, Ativo e o quadro "Usuário" (inclusão e alteração, só leitura), escondido enquanto
  o papel está sendo incluído (`AtivarTabOutro/Prospecto`).

**Contador**
- **VAL-CT-01 (CRC):** a coluna `CRC` não aceita nulo. O legado não tem mensagem: gravar sem CRC dá erro de banco.
- **VAL-CT-02 (CPF do contador):** o setter `CpfContador` valida os dígitos (`ValidacaoCpfCnpj`). CPF vazio é aceito.
  CPF inválido: com `AceitaCnpjCpfInvalido` desligado → "CNPJ ou CPF inválido." (`ValorInvalidoMensagem.CnpjCpfInvalido`);
  ligado → aceita. Na tela, com o parâmetro ligado, o legado pergunta "CPF/CNPJ é inválido. Deseja aceitar assim mesmo ?"
  e, com "Não", limpa o campo (`EmitirMsgCpfCnpjInvalido`).
- **OP-CT-01 (entidade física):** ao gravar, o nome e o CPF do contador são sempre copiados da própria entidade
  (`OnBeforeExecutarPersistir`, l. 85–89). Alterar o nome ou o CPF de uma entidade física contadora regrava o contador
  (`SetStateBinderContador`).
- **OP-CT-02 (entidade jurídica):** o nome e o CPF do contador são digitados na aba (o quadro só aparece para jurídica,
  `LigarControlesContador`). Se um dos dois estiver vazio, a tela avisa, sem impedir: "Para a entidade jurídica do tipo
  'Contador' é aconselhável informar o nome e o CPF do contador." (`SetInfoContador`).
- **OP-CT-03 (inclusão, alteração):** como OP-PO-01/02, com CRC, Ativo, nome e CPF.
- **OP-CT-04 (desmarcar):** exclui a linha. Se alguma filial apontar para o contador (`GLOFILIAL.IDGLOCONTADOR`), o
  legado falha com erro de FK do banco, sem mensagem.
- **UI-CT-01:** a aba tem CRC, Ativo, o quadro Nome/CPF do contador (só jurídica) e o quadro "Usuário".

## 4. Decisões para aprovação

- **PC-D1: uma aba para cada papel na tela da Entidade, como no legado**, no lugar do aviso "em migração". Prospecto
  e Outro: Categoria (`Lookup` categoria), Ativo e o quadro de inclusão/alteração. Contador: CRC, Ativo, Nome e CPF do
  contador (só jurídica) e o quadro de inclusão/alteração. O quadro fica escondido enquanto o papel não foi gravado.
- **PC-D2: os dados viajam junto com a Entidade**, como no Representante: `SalvarEntidadeDto.Prospecto`, `.Outro` e
  `.Contador`. Marcou → cria ou atualiza; desmarcou → exclui. Bloco ausente: o servidor só cria a linha com os padrões
  quando o papel é marcado, e não mexe numa linha já gravada. Para o Contador, bloco ausente com papel marcado e sem
  linha gravada é recusado pelo CRC (PC-D3).
- **PC-D3: mensagem nova para o CRC vazio:** "Deve ser informado o CRC." No legado era erro de banco. O servidor corta
  o CRC em 15, o nome em 50 e o CPF em 14, os tamanhos das colunas.
- **PC-D4: o CPF do contador segue a regra do CPF do sócio e do contato (VAL-CT-02):** o servidor recusa com
  "CNPJ ou CPF inválido." quando o parâmetro está desligado; a tela pergunta ao sair do campo quando está ligado
  (o `cpfCnpj.ts` que já existe). Na entidade física, o servidor grava o nome e o CPF da própria entidade (OP-CT-01), e o
  quadro não aparece.
- **PC-D5: o aviso da jurídica (OP-CT-02) aparece ao gravar, sem impedir**, com o texto do legado, junto com o aviso de
  sucesso da gravação.
- **PC-D6: tirar o papel de um contador ligado a filial é recusado com mensagem nova:** "O contador está vinculado a
  filiais e não pode ser excluído." Mesmo padrão do representante (RP-D3); vale ao desmarcar o papel e ao excluir a
  Entidade. A coluna `GLOFILIAL.IDGLOCONTADOR` é mapeada só para essa leitura.

## 5. Tela

Abas **Prospecto**, **Outro** e **Contador** (cada uma quando o papel está marcado):
- Prospecto / Outro: Categoria — `<Lookup tipo="categoria">`, opcional; Ativo, padrão marcado; quadro "Usuário".
- Contador: CRC (obrigatório, até 15); Ativo; quadro "Contador" com Nome (até 50) e CPF (máscara de CPF), só para
  jurídica; quadro "Usuário".

## 6. Servidor

- Entidades `Prospecto`, `EntidadeOutro`, `Contador` (POCOs) + mappings Fluent API (`GloProspecto`,
  `GloEntidadeOutro`, `GloContador`) + DbSets. `Filial` ganha `IdContador` (`IDGLOCONTADOR`), só para a trava PC-D6.
- `EntidadePapeisSimplesService` (Prospecto e Outro, que são iguais) e `EntidadeContadorService`:
  `SincronizarAsync(id, marcado, dto)`, `ObterAsync(id)`, `MotivoNaoExcluirAsync(id)` (Contador).
- `EntidadeService.ProcessarPapeisAsync` chama os serviços novos; a exclusão da Entidade confere o motivo do contador.
- `EntidadeController`: `GET {id}/prospecto`, `GET {id}/outro`, `GET {id}/contador`.

## 6a. Notas da implementação

- Os três papéis ficaram num serviço só, `EntidadePapeisSimplesService`, e as entidades herdam de uma base POCO com o
  id, Ativo e a auditoria (`PapelAuditado`; `PapelComCategoria` para Prospecto e Outro). O id fica como `Id`, mapeado
  para `IDGLOPROSPECTO`, `IDGLOENTIDADEOUTRO` e `IDGLOCONTADOR`.
- PC-D5: o aviso volta na resposta da gravação (`Entidade.AvisoContador`, não é coluna), junto com os outros avisos da
  Entidade, e é calculado sobre o contador gravado.
- OP-CT-01: na física, o contador é regravado a cada gravação com o papel marcado, mesmo sem o bloco, para seguir o
  nome e o CPF da entidade (como o `SetStateBinderContador` do legado).
- Regra 21: entraram no manifesto `Prospecto.cs`, `EntidadeOutro.cs`, `Contador.cs` e o trecho
  `AcessoGlobalFactory.cs|886-897`. A leitura nova do `AceitaCnpjCpfInvalido` (l. 893) foi para o PAR-03, com os dois
  testes do contador. Continuam 67 parâmetros e 44 lacunas.
- Saíram do front os campos antigos inventados do contador, do prospecto e do outro (`contadorCpf`, `contadorNome`,
  `contadorCrc`, `coAtivo`, `idCategoriaOutro`, `ouAtivo`, `idCategoriaProspecto`, `prAtivo`) e a validação antiga
  "Nome do contador é obrigatório", que não existe no legado.

## 7. Testes

- Unidade (SQLite): para cada papel, inclusão com padrões e com dados; alteração com auditoria; desmarcar exclui;
  bloco ausente não mexe na linha gravada; leitura com nomes dos usuários. Prospecto/Outro: categoria inexistente e
  sintética. Contador: CRC vazio; cortes de tamanho; CPF inválido com o parâmetro desligado (recusa) e ligado (aceita);
  física copia nome e CPF da entidade; jurídica grava os digitados; desmarcar com filial ligada recusa.
- Banco de dev (com rollback): colunas das três tabelas e da `GLOFILIAL.IDGLOCONTADOR`; marcar e desmarcar os três
  papéis numa entidade real.
- Regra 21: o trecho de `Contador.cs` no manifesto, com os dois valores de `AceitaCnpjCpfInvalido` cobertos.
- Front (Vitest): conversão dos blocos para o servidor; quadro do contador só para jurídica; aviso da jurídica sem
  nome ou CPF; guarda de fonte de que as abas usam o `Lookup` categoria e não têm mais o aviso "em migração".
