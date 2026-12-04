export const LIMITE_DA_IMAGEM = 1024 * 1024;

/** Conteúdo do arquivo em Base64, sem o prefixo "data:". */
export const lerComoBase64 = (arquivo: File) =>
  new Promise<string>((resolver, rejeitar) => {
    const leitor = new FileReader();
    leitor.onload = () => resolver(String(leitor.result).split(",")[1] ?? "");
    leitor.onerror = () => rejeitar(leitor.error);
    leitor.readAsDataURL(arquivo);
  });
