# Waca — guia compacto da marca monocromática R02

## Decisão visual
O proprietário aprovou o desenho vetorizado R01 e pediu expressamente em 30/11/2026 que **toda a marca seja de uma única cor**: preto puro (`#000000`) sobre fundo claro ou branco puro (`#FFFFFF`) sobre fundo escuro. O desenho e lettering continuam geometricamente idênticos à vetorização anteriormente aprovada. Não utilizar combinações de grafite com cinza ou verde **dentro da marca**.

A interface Waca pode continuar utilizando branco, cinza claro e verde pastel; a regra monocromática incide sobre a marca, não sobre todo o aplicativo.

## Arquivos de referência e mestre
- Referência raster original inalterada: `00-REFERENCIAS/WACA-REFERENCIA-VISUAL-APROVADA.png` (SHA-256 `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`).
- Geometria aprovada: vetor R01 conservado. Hash do antigo mestre `c718e9c53c27eeaf8a6c59511b9d8f8595c9e5dd3b3620f172788a0d97e44fe2`.
- **Principal preto:** `02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-PRETA.svg`.
- **Principal branco:** `02-LOGO-VETORIAL/principal/WACA-LOGO-MASTER-MONOCROMATICA-BRANCA.svg`.
- Estruturas `horizontal`, `vertical`, `simbolo` e `wordmark` em versões `preta` e `branca` (SVG, PDF vetorial e PNG transparente).
- Letras são caminhos vetoriais verdadeiros; não é necessário instalar uma fonte para mostrar o wordmark.

## Uso da marca
- Sobre fundo branco ou claro: logotipo **preto puro**.
- Sobre fundo preto ou escuro: logotipo **branco puro**.
- Fundo verde pastel `#A7DEB8` é permitido com logotipo **inteiramente branco**; o verde nunca colore partes da vaca.
- O interior vazado da marca é **transparência/negativo**, não uma segunda cor. Não adicionar preenchimento cinza ao focinho.
- SVGs ativos têm fundo transparente, viewBox e caminhos; PDFs são vetoriais.

## Ícone de aplicativo
- A face foi ampliada dentro do quadrado **de aproximadamente 54% a 81% da largura visível do tile** (tamanhos aferidos visualmente: geometria ampliada sem redesenho). A escala documentada de novo ícone coloca a largura visível em cerca de 81% do canvas, preservando margens laterais próximas de 9,5%.
- Recomendado: `03-EXPORTACOES-PNG/icone-app/waca-icone-branco-fundo-verde-1024x1024.png` ou `waca-icone-preto-fundo-branco-1024x1024.png`. Alternativa escura com logo inteiramente branca sobre preto.
- Os PNGs de ícone de app possuem **fundo sólido quadrado**. O sistema aplica sua própria máscara de cantos em produção; as pranchas de demonstração usam cantos arredondados apenas na prévia.
- Favicon/símbolo transparente de 16 a 1024 px nas versões preta e branca. Em 16 px alguns detalhes perdem definição; recomenda-se 32 px ou mais quando possível.

## Tipografia e cores auxiliares
- UI: Inter ou similar, sem distribuição de arquivos de fonte.
- Cores de interface ainda candidatas (não necessariamente tokens homologados): grafite `#292D2C`, superfícies `#EFF1F1`, verde `#A7DEB8`, texto secundário `#535E58`, bordas `#DFE6E2`.
- **Essas cores não se aplicam aos contornos da marca**; apenas preto/branco.

## Recomendações de proteção
- Não alterar proporção, inclinação, curva da expressão ou posição de olhos, orelhas e chifres.
- Não empregar degradês, sombras, emojis, novos mascotes ou recolorir partes isoladas.
- Margem mínima indicativa equivalente a aproximadamente 1/4 da altura do focinho em composições de logo; regra candidata até homologação.
- Logo horizontal: largura sugerida a partir de 120 px; símbolo ideal a partir de 32 px.

## Uso futuro
- GitHub: logo horizontal preta (fundos claros) ou branca (fundos escuros).
- React/PWA: arquivos SVG originais, sem raster embutido; o ícone quadrado deve ser exportado com fundo apropriado para a plataforma.
- Portfólio: imagens estáticas são **conceituais**, não imagens de um frontend React em produção.
- Nenhum repositório foi alterado nesta missão.
