# WACA — pacote visual monocromático R02

**Atualização solicitada:** logo toda preta ou toda branca, e símbolo maior no ícone do aplicativo.

## Estrutura
- `00-REFERENCIAS` — imagem original aprovada, preservada para rastreabilidade.
- `01-IMAGENS-DO-PRODUTO` — seis PNGs conceituais com a marca preta aplicada; originais anteriores arquivados.
- `02-LOGO-VETORIAL` — vetores verdadeiros SVG e PDF preto/branco para principal, horizontal, vertical, símbolo e wordmark.
- `03-EXPORTACOES-PNG` — PNGs transparentes preto/branco e ícones quadrados 1024px com rosto ampliado.
- `04-APLICACOES` — prancha da marca e comparação antes/depois do ícone.
- `05-DOCUMENTACAO` — guias, relatório e manifesto SHA-256.

**Para o desenvolvedor:** usar os SVGs monocromáticos de `02-LOGO-VETORIAL`, não recolorir a imagem de referência original. O ícone de app 1024px usa fundo sólido com o símbolo em preto ou branco. Este pacote não modifica o código React nem qualquer repositório GitHub.
