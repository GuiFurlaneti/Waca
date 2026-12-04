/** Máscara visual 000.000.000-00; a API recebe e normaliza. */
export function mascararCpf(texto: string): string {
  const d = texto.replace(/\D/g, "").slice(0, 11);
  return d.replace(/^(\d{3})(\d)/, "$1.$2").replace(/^(\d{3}\.\d{3})(\d)/, "$1.$2").replace(/^(\d{3}\.\d{3}\.\d{3})(\d)/, "$1-$2");
}
