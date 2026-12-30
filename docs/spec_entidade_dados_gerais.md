# Spec — Entidade: Dados gerais da física e da jurídica (RV-39)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (DG-D1..DG-D6 como propostas) · 1.1 — PAR-51 e os dois defeitos da seção 1.1, achados ao implementar
> **Módulo:** MOD-02 (Acesso Global) · **Tela:** Entidade (FEntidade), aba Dados gerais e cabeçalho
> **Item da lista RV:** RV-39 (inclui TE-D3 da `spec_cadastro_tipo_especifico.md`)
> **Legado:** `Entidade.cs`, `EntidadeFisica.cs`, `EntidadeJuridica.cs` (servidor) e `FEntidade.cs` (cliente)

## 1. Situação hoje

A tela mostra os campos dos Dados gerais, mas o servidor só grava parte deles:

| Grava hoje | Não grava (ou grava errado) |
|---|---|
| Nome, CPF, CNPJ, RG, inscrições, e-mails, home page, observação, Ativo, papéis | Sexo, estado civil, nascimento, órgão emissor e data de emissão do RG, grau de instrução, cidade de nascimento, "física com característica de jurídica" |
| | Regime tributário, enquadramento |
| | Natureza jurídica, contribuinte ICMS, "Anexar boleto no e-mail da NF-e", tipo específico |
| | **Razão social:** a alteração grava sempre o Nome por cima da razão social (defeito) |

**Regra 19 — achado grave.** Os cinco enumerados dos Dados gerais no sistema novo usam códigos inventados. O banco (`GLOTIPOENUMERADO`) tem os mesmos códigos do legado:

| Enumerado | Sistema novo hoje | Legado = banco |
|---|---|---|
| Sexo (pai 198) | 1, 2, 3 | 199 Masculino, 200 Feminino |
| Estado civil (pai 201) | 1..6 | 202 Solteiro(a), 203 Casado(a), 204 Desquitado(a), 205 Divorciado(a), 206 Viúvo(a) |
| Regime tributário (pai 191) | 1, 2, 3 | 192 Simples Nacional, 193 Lucro real, 194 Lucro presumido, 844 Simples Nacional (excesso sublimite), 2009 MEI - Simples Nacional |
| Enquadramento (pai 89) | 1..4 | 90 EPP, 91 ME, 92 Normal, 1087 MEI |
| Contribuinte ICMS (pai 1146) | 1, 2, 9 | 1147 Contribuinte, 1148 Isento, 1149 Não contribuinte |

Como o banco e o legado têm os mesmos códigos, os cinco continuam `enum`, agora com os códigos certos, e o servidor confere o código ao gravar.

### 1.1 Achados ao implementar (v1.1)

- **Nome e razão social trocados na jurídica:** o servidor grava o campo "Razão social" da tela no Nome e o "Nome / Nome fantasia" na razão social. A correção entra na OP-DG-03 (Nome = Nome, razão social = razão social, como o legado liga os campos).
- **Mais dois `enum` com códigos inventados:** `StatusCnpjCpf` (1..5; legado e banco: 94 Certo, 95 Errado, 96 Não informado) e `TipoValidacaoCampo` (0..2; legado e banco: 1160, 1161, 1162). Nenhum código lê os valores deles: o sistema novo grava `IDSTATUSCNPJCPF` = 0, como o legado na inclusão, e os parâmetros de validação são lidos pelo nome. Corrijo os códigos sem mudar comportamento; o rótulo "Permitir sem validação" da tela de parâmetros passa a corresponder ao valor "NaoValidar" gravado pelo legado.
- **E-mails sem campo na tela:** a tela nova envia os cinco e-mails, a home page e a observação, mas não tem onde preenchê-los, e o servidor não confere os e-mails. No legado eles ficam na aba E-mail (com "Anexar boleto no e-mail da NF-e") e na Observação. Entram nos Dados gerais, numa seção "E-mail e observação", com a VAL-DG-07.
- **Parâmetro de enumerado é lido pelo nome** (`ParametroValor.GetEnumerator`): valor gravado como número (o dev tem `TipoValidacaoInscricaoEstadual` = "1161") ou sem valor vale 0.

**Dados do dev:**
- Sexo, estado civil, regime e enquadramento estão 0 em todas as linhas (o legado grava 0 quando não informado).
- Contribuinte ICMS: 59 com 1147, 83 com 1148, 334 com 1149, e 2 com 0 — as entidades 1001 e 10004, criadas pelo sistema novo.
- Natureza jurídica: 1 entidade com 22. Tipo específico: nenhuma. Anexar boleto: todas 0.

## 2. Campos (o que a tela do legado liga)

**Entidade (GLOENTIDADE):** Natureza jurídica (`IDGLONATUREZAJURIDICA`, Lookup `naturezaJuridica`), Contribuinte ICMS (`IDINDICADORCONTRIBUINTEICMS`), Anexar boleto no e-mail da NF-e (`ANEXARBOLETOEMAILNFE`, aba E-mail), Tipo específico (`IDGLOTIPOESPECIFICOENTIDADE`, Lookup `tipoEspecificoEntidade`).

**Física (GLOENTIDADEFISICA):** Sexo (`IDSEXO`), Estado civil (`IDESTADOCIVIL`), Nascimento (`DATANASCIMENTO`), Órgão emissor (`ORGAOEMISSORRG`), Emissão do RG (`DATAEMISSAORG`), Grau de instrução (`IDRHGRAUINSTRUCAO`, Lookup `grauInstrucao`), Cidade de nascimento (`IDGLOCIDADE`, Lookup `cidade`), Física com característica de jurídica (`FISICATIPOJURIDICA`).

**Jurídica (GLOENTIDADEJURIDICA, também para a física com característica de jurídica):** Razão social (`RAZAOSOCIAL`), Regime tributário (`IDREGIMETRIBUTARIO`), Enquadramento (`IDENQUADRAMENTO`).

Todas as FKs já têm cadastro no sistema novo (Regra 18): Natureza jurídica (PX-24), Grau de instrução (PX-25), Cidade (PX-20b) e Tipo específico (PX-23).

## 3. Regras

| ID | Regra (legado) | Mensagem |
|---|---|---|
| VAL-DG-01 | Nascimento anterior a hoje (`GlobalUtil.ValidarDataInformadaDataAtual`). | "A data nascimento '{0}' informada deve ser INFERIOR a data atual ({1})." |
| VAL-DG-02 | Emissão do RG não anterior ao nascimento. | "A data emissão RG '{0}' informada deve ser SUPERIOR a data de nascimento ({1})." |
| VAL-DG-03 | Emissão do RG anterior a hoje. | "A data emissão RG '{0}' informada deve ser INFERIOR a data atual ({1})." |
| VAL-DG-04 | Código de sexo, estado civil, regime, enquadramento e contribuinte conferido contra o enumerado (Regra 19). | "Código de {campo} inválido: {código}." (nova) |
| OP-DG-01 | **Contribuinte ICMS padrão** (`SetIndicadorContribuinteICMSDefault`): física sem característica de jurídica → Não contribuinte (1149); senão Contribuinte (1147). Aplica ao criar e ao trocar o tipo de pessoa. | — |
| OP-DG-02 | Contribuinte = Isento → inscrição estadual vira "ISENTO" (já existe no servidor; a tela passa a preencher também). | — |
| OP-DG-03 | **Razão social:** na inclusão vem preenchida com o Nome (`SetRazaoSocialDefault`); se ficar vazia, grava o Nome (`razaoSocialPersistir`). Na alteração grava a razão social informada (corrige o defeito de hoje). | — |
| OP-DG-04 | **Trocar para física sem característica de jurídica** (ou desmarcar a característica) limpa inscrição estadual, municipal e SUFRAMA, põe Não contribuinte e descarta os dados da jurídica (`LimparEdicaoPessoa`). Marcar a característica copia o Nome para a razão social. | — |
| OP-DG-05 | **Sexo padrão** (PAR-42 `SexoPadrao`): na inclusão de física, o sexo vem do parâmetro (`EntidadeFisica.AmbienteAssimilado`). | — |
| VAL-DG-06 | **Inscrição estadual do contribuinte** (PAR-51 `TipoValidacaoInscricaoEstadual`, `ValidarInscricaoEstadual`): só para jurídica ou física com característica de jurídica, contribuinte (1147) e inscrição vazia. NaoValidar → passa; Avisar → grava e devolve o aviso; qualquer outro valor (inclusive 0: sem valor ou número gravado) → recusa. | Avisar: "Para a entidade do tipo 'Contribuinte do ICMS', é aconselhável preenchimento da inscrição estadual para controles fiscais(nota e sped)." · Recusa: "Para a entidade do tipo 'Contribuinte do ICMS', deve ser informado a inscrição estadual para controles fiscais(nota e sped)." |
| VAL-DG-07 | **E-mails** (`Entidade.ValidarEmail`, texto 8): Email, EmailCompra, EmailFinanceiro, EmailVenda e EmailNFE, cada um pela expressão de `Funcoes.ValidaEnderecoEmail` (vários separados por ";"). O servidor não conferia. | "O endereço de e-mail informado '{0}' não está preenchido corretamente." |
| VAL-DG-05 | Razão social obrigatória para jurídica e física com característica de jurídica (coluna NOT NULL; `binderControlPJ.ValidateRequiredControls`). | já existe na tela |
| **Tipo específico (RV-39b)** | | |
| OP-TE-01 | Ao criar e ao trocar o tipo de pessoa, o tipo específico vem do parâmetro PAR-48 (física) ou PAR-49 (jurídica) (`SetDefaultTipoEspecificoEntidade`). | — |
| VAL-TE-01 | O tipo do parâmetro precisa ser do mesmo tipo de pessoa (`ValidarTipoEspecificoEntidadeDefault`). | "Para o parâmetro 'Tipo específico entidade padrão p/ pessoa '{0}', deve ser informado o tipo específico da entidade do tipo '{0}'." |
| VAL-TE-02 | O tipo escolhido precisa ser do tipo de pessoa da entidade (filtro da busca). | "Deve ser informado tipo específico da entidade do tipo '{0}'." |
| OP-TE-02 | Tipo específico de física com "Auto marcar física/jurídica" marca a característica de jurídica (`SetEntidadeFisicaJuridicaTipoEspecifico`). | — |
| VAL-TE-03 | **Obrigatoriedade** (`ValidarConfiguracaoTipoEspecificoEntidade`), só quando o tipo específico está vazio: PAR-52 vale para todos; se não bloquear e a entidade é cliente ativo, vale o PAR-53; se ainda não bloquear e é fornecedor ativo, vale o PAR-54. Avisar → aviso e grava; Avisar e não salvar → recusa. | Avisar: "É recomendado preencher o tipo específico da entidade." · Bloquear: "Deve ser informado o tipo específico da entidade." |

## 4. Decisões para aprovação

- **DG-D1 — duas tarefas:** **RV-39a** = enumerados (Regra 19) e todos os campos da seção 2, menos o tipo específico, com OP-DG-01..05 e VAL-DG-01..07. **RV-39b** = tipo específico com PAR-48/49/52/53/54 (OP-TE-01/02, VAL-TE-01..03). Cada uma com branch, commit e PR.
- **DG-D2 — códigos dos enumerados:** corrigir os cinco `enum` para os códigos do legado (seção 1), no servidor e na tela. Os valores que não existem no legado (sexo "Outro", estado civil "Separado" e "União estável", regime "Regime normal", enquadramento "Demais") saem.
- **DG-D3 — valor 0 no banco:** 0 ou NULL é lido como "não informado". Ao gravar sem valor, grava 0, como o legado. O contribuinte ICMS (NOT NULL) nunca fica sem valor: 0 lido vira o padrão da OP-DG-01 na tela, e o usuário confirma ao gravar. Não mexo nos dados das entidades 1001 e 10004.
- **DG-D4 — Inscrição rural:** no legado ela fica no painel do papel **Cliente**, não nos Dados gerais, e não existe coluna dela nas tabelas da Entidade. Sai dos Dados gerais e vai para o papel Cliente (etapa 2), registrada como RV.
- **DG-D5 — obrigatoriedades inventadas na tela:** hoje a tela exige natureza jurídica, regime e enquadramento da jurídica, e a inscrição estadual de todo contribuinte. O legado não exige nenhuma delas (a inscrição estadual segue o parâmetro TipoValidacaoInscricaoEstadual, VAL-DG-06, conferido no servidor). Proponho tirar essas quatro exigências da tela.
- **DG-D6 — onde ficam as regras:** a tela aplica os padrões e as datas ao editar; o servidor confere de novo ao gravar (VAL-DG-01..04, 06 e 07, VAL-TE-01..03) e aplica os padrões na inclusão (OP-DG-01, 03, 05; OP-TE-01).

## 5. Parâmetros (Regra 21)

- RV-39a: PAR-42 `SexoPadrao` (enumerado Sexo, lido pelo nome: Masculino, Feminino, sem valor) e PAR-51 `TipoValidacaoInscricaoEstadual` (NaoValidar, Avisar, BloquearSalvar, sem valor, número), teste por valor. Teto de lacunas 54 → 52.
- RV-39b: PAR-48, 49, 52, 53 e 54, teste por valor. Teto 52 → 47.
- Os arquivos do legado já estão no manifesto; confiro com `extrair.py` que nenhum parâmetro novo aparece.

## 6. Testes

- Serviço (SQLite): um teste por VAL/OP, com os códigos dos enumerados conferidos contra a lista do legado.
- BancoReal com rollback: gravar uma física e uma jurídica reais com todos os campos e ler de volta os códigos gravados; trava que compara cada `enum` com o `GLOTIPOENUMERADO` do banco.
- Front (Vitest): padrões ao trocar o tipo de pessoa e a característica de jurídica, datas, e as opções de cada combo com os códigos do legado.
