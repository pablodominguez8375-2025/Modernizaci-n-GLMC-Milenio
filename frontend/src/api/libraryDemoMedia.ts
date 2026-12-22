// Medios de ejemplo de la demo de la Biblioteca (portadas y PDF). Solo se cargan bajo demanda en la demo; el sistema real
// no los usa. Van en su propio módulo para no engordar el bundle de la portada pública (initial-load-budget).
// Demo: portadas de ejemplo para que Pages muestre lo mismo que el sistema real (el Bibliotecario puede cambiarlas o quitarlas).
export const demoCoverIds = new Set<string>(['demo-magazine-3', 'demo-book-1'])
export function demoCoverSvg(id: string) {
  const hue = [...id].reduce((total, char) => total + char.charCodeAt(0), 0) % 360
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 300 200"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="hsl(${hue} 45% 28%)"/><stop offset="1" stop-color="hsl(${(hue + 40) % 360} 50% 42%)"/></linearGradient></defs><rect width="300" height="200" fill="url(#g)"/><path d="M150 50 L190 130 H110 Z" fill="none" stroke="#e9d9a6" stroke-width="4"/><circle cx="150" cy="100" r="14" fill="#e9d9a6"/></svg>`
}
export function demoPdf() {
  const objects = ['<< /Type /Catalog /Pages 2 0 R >>', '<< /Type /Pages /Kids [3 0 R] /Count 1 >>', '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 420 595] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>', '', '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>']
  const stream = 'BT /F1 18 Tf 40 520 Td (Documento demostrativo) Tj 0 -28 Td /F1 12 Tf (Este PDF es de ejemplo para la demo de la Biblioteca.) Tj ET'
  objects[3] = `<< /Length ${stream.length} >>\nstream\n${stream}\nendstream`
  let pdf = '%PDF-1.4\n'; const offsets: number[] = []
  objects.forEach((body, index) => { offsets.push(pdf.length); pdf += `${index + 1} 0 obj\n${body}\nendobj\n` })
  const xref = pdf.length
  pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n${offsets.map(offset => `${String(offset).padStart(10, '0')} 00000 n \n`).join('')}trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF`
  return pdf
}

