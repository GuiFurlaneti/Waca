# Marca Waca: ativos vetoriais (pacote R03)

> **Esta pasta é a fonte atual dos vetores da marca.** O pacote histórico `docs/ux/WACA-UX-HANDOFF-FINAL/` continua sendo a fonte do **protótipo** R05.1-FINAL e da imagem raster original, e não foi alterado.

## Origem

| Item | Valor |
|---|---|
| Pacote-fonte | `WACA-PORTFOLIO-DESIGN-MONOCROMATICO-R03.zip` (20.361.238 bytes) |
| SHA-256 do zip | `04849214fa5890496ad16624cfc5442f64924b4911b76c734874dc4f5575c8e6` |
| Onde foi encontrado | Arquivos locais do proprietário (quatro cópias com o mesmo hash), em 30/11/2026 |
| Identificação interna | A documentação interna do pacote se intitula **"R02"**, embora o pacote seja entregue como R03. Os arquivos são os mesmos |
| Integridade | `R03/05-DOCUMENTACAO/MANIFESTO-ARQUIVOS.md` lista 84 arquivos. No pacote completo, 83 conferem. A linha do próprio manifesto não pode conferir, porque um arquivo não consegue conter o próprio hash. Nesta pasta, os **26 arquivos copiados conferem** com o manifesto |

O subconjunto copiado está em `R03/`, com **os mesmos caminhos do pacote**, para que cada arquivo possa ser conferido no manifesto. O `.gitattributes` desta pasta impede a conversão de fim de linha.

## Decisão visual registrada no pacote

Segundo `R03/05-DOCUMENTACAO/WACA-GUIA-DA-MARCA.md`:
- A geometria vetorizada **R01** foi aprovada.
- Em 30/11/2026 o proprietário pediu que **toda a marca tenha uma única cor**: **preto puro** (`#000000`) sobre fundo claro ou **branco puro** (`#FFFFFF`) sobre fundo escuro, incluindo verde pastel. Não há variante colorida ativa.
- A interface pode continuar usando branco, cinza e verde pastel; a regra monocromática vale só para a marca.
- Os valores exatos da paleta da interface e algumas regras de aplicação (margem mínima, tamanhos) continuam **candidatos, sujeitos a homologação**.

## Arquivos mestres

| Função | Arquivo | SHA-256 |
|---|---|---|
| Logo principal, preta (fundos claros) | `R03/02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-PRETA.svg` | `d4518523a8d31358ba63004d82fbab2b3d5119efb13f26d29317840c516990ff` |
| Logo principal, branca (fundos escuros ou verde) | `R03/02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-BRANCA.svg` | `9b3d1f71df60c3c4f7d50981b3cd71a5042583a20efa836908737d5d28674e50` |
| Símbolo, preto | `R03/02-LOGO-VETORIAL/simbolo/waca-simbolo-preta.svg` | `34d25d84f572eeab4928aa8673f17387b2894750cd3c6e26c5604c282f2e6019` |
| Símbolo, branco | `R03/02-LOGO-VETORIAL/simbolo/waca-simbolo-branca.svg` | `11d01b2ae6b7d742794efa91324ad222267a8451f3006d36488e67afec818690` |

Os mestres monocromáticos têm o mesmo conteúdo binário de `horizontal/waca-horizontal-{preta,branca}.svg`. Todos os SVGs foram conferidos:
- só têm caminhos vetoriais e não embutem raster;
- só usam os preenchimentos `#000000`, `#FFFFFF` ou `none`;
- o letreiro é desenhado em caminhos, então não depende de fonte instalada.

### Divergência a resolver pelo proprietário

A missão WACA-HANDOFF-02 esperava dois arquivos que **não existem** no pacote R03 nem em outros arquivos locais pesquisados (Downloads, portfólio e pasta do usuário):

| Esperado | SHA-256 esperado | Situação |
|---|---|---|
| `02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-APROVADA.svg` | `c718e9c53c27eeaf8a6c59511b9d8f8595c9e5dd3b3620f172788a0d97e44fe2` | **Ausente.** O guia R03 cita esse hash como o **"antigo mestre"** R01, cuja geometria foi conservada nas versões monocromáticas |
| `02-LOGO-VETORIAL/simbolo/WACA-SIMBOLO-MASTER-APROVADO.svg` | `c60db789083af96a2050fbb9241f45fc9f922324c611ae479ad5d31241052ce1` | **Ausente.** Não é citado no pacote R03 |

Variantes "original", "grafite" e "colorida" pedidas na missão também não existem no R03, que é monocromático por decisão registrada no próprio guia. Como referência das cores originais, use a imagem raster preservada em `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/WACA-REFERENCIA-VISUAL-APROVADA.png` e a comparação `R03/00-REFERENCIAS/WACA-COMPARACAO-LOGO-VETOR-R01.png`.

**Nada foi reconstruído.** Se o mestre R01 (`c718e9c5…`) e o símbolo (`c60db789…`) forem necessários, o proprietário precisa fornecê-los, ou confirmar que os mestres monocromáticos acima são os oficiais.

## Como o frontend deve usar

| Uso | Arquivo |
|---|---|
| Cabeçalho em fundo claro | `waca-horizontal-preta.svg` (ou o mestre preto) |
| Cabeçalho em fundo escuro ou verde pastel `#A7DEB8` | `waca-horizontal-branca.svg` (ou o mestre branco) |
| Layout vertical | `vertical/waca-vertical-{preta,branca}.svg` |
| Só o letreiro | `wordmark/waca-wordmark-{preta,branca}.svg` |
| Favicon ou símbolo | `simbolo/waca-simbolo-{preta,branca}.svg` (ideal ≥ 32 px; em 16 px há perda de detalhe) |
| Ícone de app (PWA) | `03-EXPORTACOES-PNG/icone-app/waca-icone-{branco-fundo-verde,preto-fundo-branco,branco-fundo-preto}-1024x1024.png`, com fundo sólido; o sistema aplica a máscara |

Regras:
- Use os **SVGs**. Não recolora a imagem raster original nem use raster embutido.
- Não altere proporção, curvas, olhos, orelhas ou chifres.
- Sem degradês, sombras ou novas mascotes. Não preencha o focinho com cinza: o vazado é transparência.
- Logo horizontal a partir de cerca de 120 px de largura. A margem mínima é indicativa (≈ ¼ da altura do focinho) até a homologação.
- Para tamanhos de PNG não incluídos aqui, exporte a partir dos SVGs.

## Imagens de apresentação (conceituais)

`R03/01-IMAGENS-DO-PRODUTO/` contém **composições estáticas conceituais**, geradas e compostas digitalmente a partir do protótipo. **Não** são capturas de um frontend implementado: o React não existe. Não as use como evidência de funcionalidade.

| Arquivo | Conteúdo |
|---|---|
| `waca-02-resumo-vaquinha.png` | Organizador: R$ 210 confirmados, R$ 430 combinados, 3 ativos |
| `waca-03-convite.png` | Convite DEC-019 (Davi, R$ 120, pendente, fora do combinado) |
| `waca-04-pagamentos.png` | Declaração de Bruno (R$ 80) em análise |
| `waca-05-minha-contribuicao.png` | Bruno: cota 180, confirmados 60, em análise 80, disponível 40; integrantes só por nome (DEC-018) |
| `waca-06-capa-portfolio.png` | Capa com três dispositivos. **Há artefatos de composição** perto do letreiro ("Waca \|", "Waca a") |
| `04-APLICACOES/prancha-de-apresentacao-monocromatica.png` | Prancha da marca |

Todas usam dados fictícios (Ana, Bruno, Carla, Davi e `davi@exemplo.com`).

Versões otimizadas em WebP, com esses artefatos de composição corrigidos, estão em [`apresentacao/`](apresentacao/LEIA-ME.md) e são as usadas no `README.md`. Os PNGs desta pasta continuam como recebidos.

## Arquivos do pacote não incluídos

Todos continuam no zip original (hash acima) e estão listados no manifesto.

| Arquivo(s) | Motivo |
|---|---|
| `01-IMAGENS-DO-PRODUTO/waca-01-minhas-vaquinhas.png` | **Contém o primeiro nome real do proprietário** na saudação. Excluído até decisão explícita do proprietário |
| `01-IMAGENS-DO-PRODUTO/originais-preservados/*` (6 PNGs, ≈ 7,9 MB) | Versões anteriores, superadas pelas aplicações com a marca vetorial |
| `02-LOGO-VETORIAL/*/*.pdf` (10 PDFs) | Equivalentes vetoriais dos SVGs incluídos; úteis para impressão, desnecessários para o frontend |
| `03-EXPORTACOES-PNG/preta/*`, `branca/*` e `icone-app/*` em 128, 256 e 512 px | Exportações raster derivadas dos SVGs ou dos ícones de 1024 px incluídos |
| `04-APLICACOES/COMPARATIVO-ICONE-ANTES-DEPOIS.png` e `waca-icone-*-previa.png` | Prévias editoriais |
| `00-REFERENCIAS/WACA-REFERENCIA-VISUAL-APROVADA.png` | Idêntico (mesmo SHA-256 `66d6ea95…`) ao arquivo já preservado em `docs/ux/WACA-UX-HANDOFF-FINAL/referencia/` |

Materiais de portfólio do proprietário que estão fora do pacote R03 (prévias de página e instruções para outro repositório) **não** fazem parte desta documentação.
