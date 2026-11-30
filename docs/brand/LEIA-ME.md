# Marca Waca — ativos vetoriais (pacote R03)

> **Esta pasta é a fonte atual dos vetores da marca.** O pacote histórico `docs/ux/WACA-UX-HANDOFF-FINAL/` continua sendo a fonte do **protótipo** R05.1-FINAL e da imagem raster original, e não foi alterado.
> Os arquivos dentro de `R03/` são cópias **byte a byte** do pacote original e **não devem ser editados**. Este LEIA-ME é a orientação de uso **vigente**; onde ele diverge dos documentos de origem em `R03/05-DOCUMENTACAO/`, a divergência está explicada aqui.

## Origem

| Item | Valor |
|---|---|
| Pacote-fonte | `WACA-PORTFOLIO-DESIGN-MONOCROMATICO-R03.zip` (20.361.238 bytes) |
| SHA-256 do zip | `04849214fa5890496ad16624cfc5442f64924b4911b76c734874dc4f5575c8e6` |
| Onde foi encontrado | Arquivos locais do proprietário (quatro cópias idênticas), em 30/11/2026 |
| Identificação interna | A documentação interna do pacote se intitula **"R02"**, embora o pacote seja entregue como R03; os arquivos são os mesmos |

### Integridade

- `R03/05-DOCUMENTACAO/MANIFESTO-ARQUIVOS.md` tem 84 entradas. Uma delas é o próprio manifesto, e essa entrada **não é uma prova de integridade válida**: um arquivo não pode conter o próprio hash. O manifesto **não foi alterado** para "corrigir" isso.
- Os **83 arquivos** listados além do manifesto foram conferidos no pacote completo e todos conferem.
- Nesta pasta, os **26 arquivos copiados** (exceto o manifesto) conferem com o manifesto, inclusive nos blobs do Git.
- O `.gitattributes` desta pasta impede a conversão de fim de linha.

## Mestres ativos e referências históricas

### Histórico de aprovação registrado no R03
Fonte: `R03/05-DOCUMENTACAO/WACA-GUIA-DA-MARCA.md` e `R03/README.md`.
1. A geometria vetorizada **R01** foi aprovada pelo proprietário.
2. Em **30/11/2026**, o proprietário pediu que **toda a marca tenha uma única cor**: preto puro (`#000000`) ou branco puro (`#FFFFFF`).
3. Os arquivos monocromáticos foram produzidos **a partir da mesma geometria R01**. Segundo o guia, o desenho e o letreiro são "geometricamente idênticos à vetorização anteriormente aprovada". O README do pacote orienta o desenvolvedor a "usar os SVGs monocromáticos de `02-LOGO-VETORIAL`".

**Ressalva:** essa afirmação de identidade geométrica é do próprio pacote. **Não foi possível comparar** com o mestre R01 original, porque esse arquivo não está disponível (ver abaixo). Os valores exatos da paleta da interface e algumas regras de aplicação (margem mínima, tamanhos) continuam **candidatos, sujeitos a homologação**.

### Mestres ativos (disponíveis e em uso)

| Função | Arquivo | SHA-256 |
|---|---|---|
| Logo principal, preta | `R03/02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-PRETA.svg` | `d4518523a8d31358ba63004d82fbab2b3d5119efb13f26d29317840c516990ff` |
| Logo principal, branca | `R03/02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-BRANCA.svg` | `9b3d1f71df60c3c4f7d50981b3cd71a5042583a20efa836908737d5d28674e50` |
| Símbolo, preto | `R03/02-LOGO-VETORIAL/simbolo/waca-simbolo-preta.svg` | `34d25d84f572eeab4928aa8673f17387b2894750cd3c6e26c5604c282f2e6019` |
| Símbolo, branco | `R03/02-LOGO-VETORIAL/simbolo/waca-simbolo-branca.svg` | `11d01b2ae6b7d742794efa91324ad222267a8451f3006d36488e67afec818690` |

Os mestres monocromáticos têm o mesmo conteúdo binário de `horizontal/waca-horizontal-{preta,branca}.svg`. Os 12 SVGs foram conferidos:
- são XML válido, com `viewBox`, só com caminhos vetoriais e sem raster embutido;
- os preenchimentos são só `#000000`, `#FFFFFF` ou `none`;
- o letreiro é desenhado em caminhos, então não depende de fonte instalada.

### Referências históricas ausentes (proveniência)

| Arquivo | SHA-256 registrado | Situação |
|---|---|---|
| `WACA-LOGO-MASTER-APROVADA.svg` | `c718e9c53c27eeaf8a6c59511b9d8f8595c9e5dd3b3620f172788a0d97e44fe2` | **Não recuperado.** O guia R03 cita esse hash como o "antigo mestre" R01 |
| `WACA-SIMBOLO-MASTER-APROVADO.svg` | `c60db789083af96a2050fbb9241f45fc9f922324c611ae479ad5d31241052ce1` | **Não recuperado.** Não é citado no pacote R03 |

Esses hashes ficam registrados **apenas como proveniência**. Nenhum arquivo foi reconstruído ou recuperado, e nenhum foi declarado como tal. A ausência deles **não impede** usar os mestres monocromáticos ativos, desde que este histórico de aprovação seja preservado (decisão operacional da missão WACA-HANDOFF-03). Variantes "grafite" ou "colorida" não existem no R03. Como referência visual das cores originais, use a imagem raster preservada em `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` e a comparação `R03/00-REFERENCIAS/WACA-COMPARACAO-LOGO-VETOR-R01.png`.

## Contraste: orientação vigente

A identidade continua monocromática (só preto ou só branco). O que muda é a **preferência de legibilidade** sobre o verde pastel.

| Fundo | Logo | Contraste medido |
|---|---|---|
| Branco `#FFFFFF` ou muito claro (`#E6F4EA`, `#EFF1F1`) | **Preta** | 21:1 / 18,5:1 |
| **Verde pastel claro `#A7DEB8`** | **Preta** | **13,8:1** (a branca daria só 1,5:1) |
| Preto `#000000` ou grafite escuro `#292D2C` | **Branca** | 21:1 / 13,9:1 |

> **Divergência com a origem:** `R03/05-DOCUMENTACAO/WACA-GUIA-DA-MARCA.md` permite a logo **branca** sobre o verde pastel e recomenda o ícone `waca-icone-branco-fundo-verde`. Esta orientação vigente **substitui** essa recomendação por legibilidade: branco sobre `#A7DEB8` tem contraste ≈ 1,5:1. O documento de origem não foi alterado.

## Como o frontend deve usar

| Uso | Arquivo |
|---|---|
| Cabeçalho em fundo branco, muito claro ou verde pastel | `R03/02-LOGO-VETORIAL/horizontal/waca-horizontal-preta.svg` (ou o mestre preto) |
| Cabeçalho em fundo preto ou grafite escuro | `R03/02-LOGO-VETORIAL/horizontal/waca-horizontal-branca.svg` (ou o mestre branco) |
| Layout vertical | `R03/02-LOGO-VETORIAL/vertical/waca-vertical-{preta,branca}.svg`, com a mesma regra de fundo |
| Só o letreiro | `R03/02-LOGO-VETORIAL/wordmark/waca-wordmark-{preta,branca}.svg` |
| Favicon ou símbolo | `R03/02-LOGO-VETORIAL/simbolo/waca-simbolo-{preta,branca}.svg` (ideal ≥ 32 px; perde detalhe em 16 px) |
| Ícone de app (PWA), preferencial | `R03/03-EXPORTACOES-PNG/icone-app/waca-icone-preto-fundo-branco-1024x1024.png` |
| Ícone de app, alternativa escura | `R03/03-EXPORTACOES-PNG/icone-app/waca-icone-branco-fundo-preto-1024x1024.png` |
| Ícone `waca-icone-branco-fundo-verde-1024x1024.png` | **Não recomendado**: contraste ≈ 1,5:1. Mantido só por fidelidade ao pacote. Se for preciso um ícone com fundo verde, gere-o com o símbolo **preto**, numa missão própria |

Regras:
- Use os **SVGs**. Não recolora a imagem raster original nem embuta raster.
- Não altere caminhos, proporções, curvas, olhos, orelhas ou chifres.
- Sem degradês, sombras ou novas mascotes. Não preencha o focinho: o vazado é transparência.
- Use a logo horizontal a partir de cerca de 120 px de largura. A margem mínima (≈ ¼ da altura do focinho) é indicativa até a homologação.
- Para tamanhos de PNG não incluídos aqui, exporte a partir dos SVGs.

## Imagens conceituais: matriz de status

Nenhuma imagem é captura de frontend implementado: o React não existe. Todas são composições estáticas geradas ou compostas digitalmente a partir do protótipo R05.1-FINAL, segundo `R03/05-DOCUMENTACAO/WACA-IMAGENS-PORTFOLIO.md` e `RELATORIO-QUALIDADE.md`.

| Nome | Finalidade | Origem | Estado de aprovação | Problemas conhecidos | Uso autorizado | Correção necessária |
|---|---|---|---|---|---|---|
| `waca-01-minhas-vaquinhas.png` | Entrada do organizador e criação | Pacote R03 (`01-IMAGENS-DO-PRODUTO/`), **somente no zip original** | **Fora do repositório** por decisão do proprietário (WACA-HANDOFF-03) | A saudação usa um nome real ("Olá, [primeiro nome do proprietário]"); a preferência é usar personagens fictícios | Nenhum neste repositório | Substituir por uma versão com nome fictício, em missão própria |
| `waca-02-resumo-vaquinha.png` | Resumo administrativo da vaquinha (organizador) | Pacote R03, copiada sem alteração | Referência conceitual, sem ressalva conhecida | Nenhum conhecido | Referência visual e de apresentação, identificada como **conceitual** | Nenhuma |
| `waca-03-convite.png` | Convite DEC-019 (nome, e-mail, cota; pendente) | Pacote R03, copiada sem alteração | Referência conceitual, sem ressalva conhecida | Nenhum conhecido | Idem | Nenhuma |
| `waca-04-pagamentos.png` | Declaração em análise (organizador) | Pacote R03, copiada sem alteração | Referência conceitual, sem ressalva conhecida | Nenhum conhecido | Idem | Nenhuma |
| `waca-05-minha-contribuicao.png` | Minha contribuição (participante; DEC-018) | Pacote R03, copiada sem alteração | Referência conceitual, sem ressalva conhecida | Nenhum conhecido | Idem | Nenhuma |
| `waca-06-capa-portfolio.png` | Capa editorial com três dispositivos | Pacote R03, copiada sem alteração | **REFERÊNCIA CONCEITUAL COM RESSALVA VISUAL — NÃO HOMOLOGADA PARA PUBLICAÇÃO** | Artefatos de composição perto do letreiro ("Waca \|", "Waca a") | Só consulta interna. **Não usar** no portfólio nem como tela definitiva | Correção visual em missão própria; nenhuma capa nova foi gerada |

As imagens 02 a 05 usam dados fictícios (Ana, Bruno, Carla, Davi e `davi@exemplo.com`). Também incluída: `R03/04-APLICACOES/prancha-de-apresentacao-monocromatica.png` (prancha da marca, conceitual).

**Versões de apresentação.** O `README.md` usa versões otimizadas em WebP da capa e das imagens 02 a 05, que ficam em [`apresentacao/`](apresentacao/LEIA-ME.md).
- Elas removem **só** os resíduos da composição do logo, inclusive os artefatos citados na linha da `waca-06`, sem mudar dados, textos, layout ou marca.
- Essas versões foram integradas pelo proprietário no portfólio (`da3599d`) e são usadas aqui por instrução dele (missão WACA-REPO-PRESENTACAO-01).
- A ressalva da matriz continua valendo para o **PNG original** da `waca-06`, que segue sem alteração em `R03/`.

## Arquivos do pacote não incluídos

Todos continuam no zip original (hash acima) e estão listados no manifesto.

| Arquivo(s) | Motivo |
|---|---|
| `01-IMAGENS-DO-PRODUTO/waca-01-minhas-vaquinhas.png` | Nome real na saudação (ver matriz) |
| `01-IMAGENS-DO-PRODUTO/originais-preservados/*` (6 PNGs, ≈ 7,9 MB) | Versões anteriores, superadas pelas aplicações com a marca vetorial |
| `02-LOGO-VETORIAL/*/*.pdf` (10 PDFs) | Equivalentes vetoriais dos SVGs incluídos; úteis para impressão, desnecessários para o frontend |
| `03-EXPORTACOES-PNG/preta/*`, `branca/*` e `icone-app/*` em 128, 256 e 512 px | Exportações raster derivadas dos SVGs ou dos ícones de 1024 px incluídos |
| `04-APLICACOES/COMPARATIVO-ICONE-ANTES-DEPOIS.png` e `waca-icone-*-previa.png` | Prévias editoriais |
| `00-REFERENCIAS/WACA-REFERENCIA-VISUAL-APROVADA.png` | Idêntico (SHA-256 `66d6ea95…`) ao arquivo já preservado em `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/` |

Materiais de portfólio do proprietário que estão fora do pacote R03 (prévias de página e instruções para outro repositório) **não** fazem parte desta documentação.
