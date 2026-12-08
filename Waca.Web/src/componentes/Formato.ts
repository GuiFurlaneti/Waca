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

/**
 * Valor digitado em reais ("1.200,50", "1200,5" ou "1200.50") como decimal com ponto. Vazio devolve ""; formato
 * ambíguo, negativo ou zero devolve null.
 */
export const valorEmReais = (texto: string): string | null => {
  const limpo = texto.replace(/R\$|\s/g, "");
  if (!limpo) return "";
  const brasileiro = /^(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$/.test(limpo);
  if (!brasileiro && !/^\d+\.\d{1,2}$/.test(limpo)) return null;
  const valor = brasileiro ? limpo.replace(/\./g, "").replace(",", ".") : limpo;
  return Number(valor) > 0 ? valor : null;
};

/** Título de Waquinha ou Rats: só a primeira letra vira maiúscula; o restante fica como foi digitado. */
export const titulo = (nome: string) => {
  const primeira = nome.split(" ")[0] ?? "";
  return /^\p{L}/u.test(primeira) && primeira === primeira.toLowerCase() ? nome.charAt(0).toUpperCase() + nome.slice(1) : nome;
};

/** Nomes de pessoas: primeira letra maiúscula em palavras todas minúsculas; siglas e grafias próprias ficam como estão. */
export const nomeProprio = (nome: string) =>
  nome
    .split(" ")
    .map((p) => (/^\p{L}/u.test(p) && p === p.toLowerCase() ? p.charAt(0).toUpperCase() + p.slice(1) : p))
    .join(" ");

/** Saldo em texto: o negativo é dito por extenso, sem depender do sinal nem da cor. */
export const saldoEmTexto = (texto: string) => (Number(texto) < 0 ? `devedor ${moeda(String(-Number(texto)))}` : moeda(texto));

/** "há 1 minuto", "há 2 dias"… a partir de um instante já passado. */
export function tempoDesde(instante: string, agora = Date.now()): string {
  const minutos = Math.floor((agora - new Date(instante).getTime()) / 60_000);
  if (minutos < 1) return "agora há pouco";
  const ha = (n: number, um: string, varios: string) => `há ${n} ${n === 1 ? um : varios}`;
  if (minutos < 60) return ha(minutos, "minuto", "minutos");
  const horas = Math.floor(minutos / 60);
  if (horas < 24) return ha(horas, "hora", "horas");
  const dias = Math.floor(horas / 24);
  if (dias < 30) return ha(dias, "dia", "dias");
  if (dias < 365) return ha(Math.floor(dias / 30), "mês", "meses");
  return ha(Math.floor(dias / 365), "ano", "anos");
}
