export const LIMITE_DA_IMAGEM = 1024 * 1024;
/** Fotos maiores que o limite são reduzidas no aparelho; acima disto nem se tenta abrir. */
export const LIMITE_DE_ORIGEM = 25 * 1024 * 1024;

export const FORMATOS_ACEITOS = ["image/png", "image/jpeg", "image/webp"];

/**
 * Devolve um arquivo dentro do limite do servidor. O que já cabe segue sem mudança; o restante vira JPEG com até
 * 1600 px no maior lado, reduzindo qualidade e dimensões até caber. Lança se a imagem não puder ser lida.
 */
export async function prepararImagem(arquivo: File): Promise<File> {
  if (arquivo.size <= LIMITE_DA_IMAGEM) return arquivo;
  const origem = await createImageBitmap(arquivo, { imageOrientation: "from-image" });
  try {
    for (let lado = 1600; lado >= 400; lado = Math.round(lado * 0.75)) {
      const escala = Math.min(1, lado / Math.max(origem.width, origem.height));
      const tela = document.createElement("canvas");
      tela.width = Math.max(1, Math.round(origem.width * escala));
      tela.height = Math.max(1, Math.round(origem.height * escala));
      const pincel = tela.getContext("2d");
      if (!pincel) break;
      // JPEG não tem transparência: o fundo fica branco.
      pincel.fillStyle = "#fff";
      pincel.fillRect(0, 0, tela.width, tela.height);
      pincel.drawImage(origem, 0, 0, tela.width, tela.height);
      for (const qualidade of [0.85, 0.7, 0.55]) {
        const reduzida = await new Promise<Blob | null>((r) => tela.toBlob(r, "image/jpeg", qualidade));
        if (reduzida && reduzida.size <= LIMITE_DA_IMAGEM) return new File([reduzida], arquivo.name, { type: "image/jpeg" });
      }
    }
  } finally {
    origem.close();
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
