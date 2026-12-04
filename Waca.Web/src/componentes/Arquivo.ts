export const LIMITE_DA_IMAGEM = 1024 * 1024;
/** Fotos maiores que o limite são reduzidas no aparelho; acima disto nem se tenta abrir. */
export const LIMITE_DE_ORIGEM = 25 * 1024 * 1024;

/** Formato real, pelos primeiros bytes: o tipo informado pelo celular pode vir vazio ou errado. */
async function formatoReal(arquivo: Blob): Promise<string | null> {
  const b = new Uint8Array(await arquivo.slice(0, 12).arrayBuffer());
  const texto = (de: number, ate: number) => String.fromCharCode(...b.slice(de, ate));
  if (b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff) return "image/jpeg";
  if (b[0] === 0x89 && texto(1, 4) === "PNG") return "image/png";
  if (texto(0, 4) === "RIFF" && texto(8, 12) === "WEBP") return "image/webp";
  return null;
}

/** Abre a imagem para redesenhar. Navegadores que falham no `createImageBitmap` ainda podem abrir pelo `<img>`. */
async function abrir(arquivo: Blob): Promise<{ imagem: CanvasImageSource; largura: number; altura: number; fechar: () => void }> {
  try {
    const mapa = await createImageBitmap(arquivo, { imageOrientation: "from-image" });
    return { imagem: mapa, largura: mapa.width, altura: mapa.height, fechar: () => mapa.close() };
  } catch {
    const endereco = URL.createObjectURL(arquivo);
    const elemento = new Image();
    elemento.src = endereco;
    try {
      await elemento.decode();
    } catch (falha) {
      URL.revokeObjectURL(endereco);
      throw falha;
    }
    return { imagem: elemento, largura: elemento.naturalWidth, altura: elemento.naturalHeight, fechar: () => URL.revokeObjectURL(endereco) };
  }
}

/**
 * Devolve um arquivo que o servidor aceita. PNG, JPEG ou WebP dentro do limite seguem sem mudança; o restante (grande
 * ou em outro formato que o aparelho saiba abrir) vira JPEG com até 1600 px no maior lado, reduzindo qualidade e
 * dimensões até caber. Lança se a imagem não puder ser lida.
 */
export async function prepararImagem(arquivo: File): Promise<File> {
  // Copia para a memória logo: alguns celulares deixam de entregar o arquivo escolhido pouco depois.
  const copia = new Blob([await arquivo.arrayBuffer()]);
  const formato = await formatoReal(copia);
  if (formato && copia.size <= LIMITE_DA_IMAGEM) return new File([copia], arquivo.name, { type: formato });
  const origem = await abrir(formato ? new Blob([copia], { type: formato }) : new Blob([copia], { type: arquivo.type }));
  try {
    for (let lado = 1600; lado >= 400; lado = Math.round(lado * 0.75)) {
      const escala = Math.min(1, lado / Math.max(origem.largura, origem.altura));
      const tela = document.createElement("canvas");
      tela.width = Math.max(1, Math.round(origem.largura * escala));
      tela.height = Math.max(1, Math.round(origem.altura * escala));
      const pincel = tela.getContext("2d");
      if (!pincel) break;
      // JPEG não tem transparência: o fundo fica branco.
      pincel.fillStyle = "#fff";
      pincel.fillRect(0, 0, tela.width, tela.height);
      pincel.drawImage(origem.imagem, 0, 0, tela.width, tela.height);
      for (const qualidade of [0.85, 0.7, 0.55]) {
        const reduzida = await new Promise<Blob | null>((r) => tela.toBlob(r, "image/jpeg", qualidade));
        if (reduzida && reduzida.size <= LIMITE_DA_IMAGEM) return new File([reduzida], arquivo.name, { type: "image/jpeg" });
      }
    }
  } finally {
    origem.fechar();
  }
  throw new Error("imagem_grande_demais");
}

/** Conteúdo do arquivo em Base64, sem o prefixo "data:". */
export const lerComoBase64 = (arquivo: File) =>
  new Promise<string>((resolver, rejeitar) => {
    const leitor = new FileReader();
    leitor.onload = () => resolver(String(leitor.result).split(",")[1] ?? "");
    leitor.onerror = () => rejeitar(leitor.error);
    leitor.readAsDataURL(arquivo);
  });
