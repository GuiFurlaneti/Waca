/** Formatação compartilhada de valores e datas (pt-BR). */
export const moeda = (texto: string) => new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" }).format(Number(texto));

export const dataCurta = (iso: string) => new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium" }).format(new Date(iso));

export const dataHora = (iso: string) => new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(iso));

/** Instante do registro no formato DD/MM/AA HH:mm. */
export const registro = (iso: string) =>
  new Intl.DateTimeFormat("pt-BR", { day: "2-digit", month: "2-digit", year: "2-digit", hour: "2-digit", minute: "2-digit" }).format(new Date(iso)).replace(",", "");

/** Dia da despesa (sem horário), de "AAAA-MM-DD" para DD/MM/AAAA. */
export const dia = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString("pt-BR");

export const hoje = () => new Date().toLocaleDateString("en-CA");

/** Aceita vírgula decimal ("150,50"); o restante é validado pela API. */
export const decimal = (texto: string) => {
  const limpo = texto.replace(/^R\$\s*/i, "").trim();
  return limpo.includes(",") ? limpo.replace(/\./g, "").replace(",", ".") : limpo;
};

/** Primeira letra maiúscula em palavras todas minúsculas; siglas e grafias próprias ficam como estão. */
export const nomeProprio = (nome: string) =>
  nome
    .split(" ")
    .map((p) => (/^\p{L}/u.test(p) && p === p.toLowerCase() ? p.charAt(0).toUpperCase() + p.slice(1) : p))
    .join(" ");
