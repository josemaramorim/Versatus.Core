"""Regra 21 — extrai do legado os parâmetros lidos pelos arquivos do manifesto.

Uso (na raiz do repositório, com o snapshot projeto_tag_1906/ presente):
    python -I scripts/parametros/extrair.py

Gera specs/parametros/inventario.json: para cada constante de Parametros.X lida, a chave
gravada no banco (geral/Parametro.cs) e os pontos de leitura (arquivo:linha). O teste
ParametrosConferidosTests confere o inventário contra a matriz e, quando o legado está
presente, contra uma nova extração (inventário desatualizado = falha).
"""
import json
import os
import re
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LEGADO = os.path.join(RAIZ, 'projeto_tag_1906')
MANIFESTO = os.path.join(RAIZ, 'specs', 'parametros', 'manifesto-legado.txt')
SAIDA = os.path.join(RAIZ, 'specs', 'parametros', 'inventario.json')
PADRAO = re.compile(r'Parametros\.(\w+)')


def main() -> int:
    if not os.path.isdir(LEGADO):
        print('projeto_tag_1906/ não encontrado: rode onde o snapshot do legado existe.')
        return 1
    fonte = open(os.path.join(LEGADO, 'geral', 'Parametro.cs'), encoding='latin-1').read()
    chaves = dict(re.findall(r'public const string (\w+) = "([^"]+)"', fonte))
    arquivos = [l.strip() for l in open(MANIFESTO, encoding='utf-8') if l.strip() and not l.startswith('#')]
    inventario = {}
    faltando = []
    for entrada in arquivos:
        # "arquivo|inicio-fim": só o trecho migrado de um arquivo grande (ex.: um método da factory).
        rel, _, trecho = entrada.partition('|')
        rel = rel.strip()
        inicio, fim = (int(x) for x in trecho.split('-')) if trecho else (1, 10**9)
        caminho = os.path.join(LEGADO, rel)
        if not os.path.isfile(caminho):
            faltando.append(rel)
            continue
        for n, linha in enumerate(open(caminho, encoding='latin-1').read().split('\n'), start=1):
            if not inicio <= n <= fim:
                continue
            for constante in PADRAO.findall(linha):
                item = inventario.setdefault(constante, {'chave': chaves.get(constante, constante), 'leituras': []})
                item['leituras'].append(f'{rel}:{n}')
    if faltando:
        print('Arquivos do manifesto que não existem no legado:', *faltando, sep='\n  ')
        return 1
    saida = {k: inventario[k] for k in sorted(inventario)}
    with open(SAIDA, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(saida, f, ensure_ascii=False, indent=2)
        f.write('\n')
    print(f'{len(arquivos)} arquivos, {len(saida)} parâmetros -> specs/parametros/inventario.json')
    return 0


if __name__ == '__main__':
    sys.exit(main())
