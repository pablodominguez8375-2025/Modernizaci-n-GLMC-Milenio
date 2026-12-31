import { useState } from 'react'
import type { MySupportCorrection } from './api/userAccounts'
import InstitutionalIcon, { type InstitutionalIconName } from './InstitutionalIcon'

type Right = { icon: InstitutionalIconName; title: string; text: string }

const rights: Right[] = [
  { icon: 'member', title: 'Saber qué datos tenemos', text: 'Puede pedir una copia de los datos personales que la Gran Logia guarda sobre usted.' },
  { icon: 'check', title: 'Corregir un dato', text: 'Si su nombre, contacto u otro dato está mal o desactualizado, puede pedir que se corrija.' },
  { icon: 'archive', title: 'Pedir que se elimine', text: 'Puede pedir que borremos un dato cuando ya no sea necesario, salvo lo que la Orden deba conservar por norma o por su registro histórico.' },
  { icon: 'shield', title: 'Oponerse o limitar su uso', text: 'Puede oponerse a un uso que no sea indispensable o pedir que se suspenda mientras se revisa su caso.' },
  { icon: 'documents', title: 'Llevar sus datos consigo', text: 'Puede pedir sus datos en un archivo que pueda guardar o entregar a otra organización.' },
]

const dataGroups: Array<{ title: string; text: string }> = [
  { title: 'Qué datos guardamos', text: 'Datos de su ficha (nombre, contacto, grado, Taller), su asistencia, sus pagos y los documentos que usted o su Taller suben.' },
  { title: 'Para qué los usamos', text: 'Solo para la vida de la Orden: llevar el Cuadro, citar a tenidas, cobrar cuotas, emitir certificados y cumplir normas.' },
  { title: 'Quién puede verlos', text: 'Cada persona ve únicamente lo que su cargo necesita. Su Taller ve su información de Taller; las oficialías de la Gran Logia ven lo propio de su función.' },
  { title: 'Acceso de soporte', text: 'Solo con fines de soporte técnico, un administrador autorizado de la plataforma puede ver su cuenta tal como usted la ve. Se le da permiso solo por un tiempo predeterminado (máximo 30 minutos), en modo solo lectura: no puede cambiar sus datos ni conocer su clave. Cada acceso queda registrado con su motivo.' },
  { title: 'Cómo los cuidamos', text: 'Acceso con su cuenta personal, registro de quién consulta o cambia datos, documentos revisados con antivirus y copias de respaldo.' },
]

/** Hallazgo 4 de la auditoría 13-10-2026 · Ley 21.719: política de privacidad en lenguaje simple y derechos del titular. */
export default function PrivacyPage({ contactEmail, onOpenProfile, onDownloadMyData, corrections = [] }: { contactEmail: string; onOpenProfile?: () => void; onDownloadMyData?: () => Promise<{ blob: Blob; fileName: string }>; corrections?: MySupportCorrection[] }) {
  const [download, setDownload] = useState<{ state: 'idle' | 'working' | 'done' | 'error'; message?: string }>({ state: 'idle' })
  const downloadData = async () => {
    if (!onDownloadMyData) return
    setDownload({ state: 'working' })
    try {
      const { blob, fileName } = await onDownloadMyData()
      const link = document.createElement('a')
      link.href = URL.createObjectURL(blob); link.download = fileName; link.click(); URL.revokeObjectURL(link.href)
      setDownload({ state: 'done' })
    } catch (error) {
      setDownload({ state: 'error', message: error instanceof Error ? error.message : 'No fue posible preparar sus datos.' })
    }
  }
  return <section className="privacy-page" aria-labelledby="privacidad-titulo">
    <h2 id="privacidad-titulo">Privacidad y mis datos</h2>
    <p>Q:.H:., sus datos son suyos. Aquí le explicamos, en simple, cómo los cuidamos y qué puede pedir.</p>
    <div className="privacy-grid">
      {dataGroups.map(group => <article key={group.title} className="privacy-card">
        <h3>{group.title}</h3>
        <p>{group.text}</p>
      </article>)}
    </div>
    {corrections.length > 0 && <>
      <h3 className="privacy-subtitle">Acciones de soporte sobre sus datos</h3>
      <p>Cuando el soporte de la plataforma corrige un dato suyo o le reenvía un aviso, queda anotado aquí: qué, quién, cuándo y por qué.</p>
      <div className="privacy-grid">
        {corrections.map(c => <article key={c.id} className="privacy-card">
          <h4>{c.label}</h4>
          {c.field === 'resend_notice'
            ? <p>Se reenvió a su correo registrado el aviso «{c.detail}». Lo hizo <strong>{c.operatorName}</strong> el {new Date(c.createdAtUtc).toLocaleDateString('es-CL', { day: '2-digit', month: 'long', year: 'numeric', timeZone: 'America/Santiago' })}.</p>
            : <p>Corregido por <strong>{c.operatorName}</strong> el {new Date(c.createdAtUtc).toLocaleDateString('es-CL', { day: '2-digit', month: 'long', year: 'numeric', timeZone: 'America/Santiago' })}.</p>}
          <p>Motivo: {c.reason}</p>
        </article>)}
      </div>
    </>}
    <h3 className="privacy-subtitle">Sus derechos</h3>
    <div className="privacy-grid">
      {rights.map(right => <article key={right.title} className="privacy-card privacy-right">
        <span className="workbench-icon" aria-hidden="true"><InstitutionalIcon name={right.icon} size={26} /></span>
        <div><h4>{right.title}</h4><p>{right.text}</p></div>
      </article>)}
    </div>
    {onDownloadMyData && <div className="privacy-how privacy-portability">
      <h3>Descargar mis datos</h3>
      <p>Q:.H:., puede llevar consigo sus datos personales: se entregan en un archivo estructurado (JSON), que otra organización o programa puede leer. Incluye su ficha, los Talleres a los que pertenece, su historial de grados y cargos, su asistencia, sus cuotas y pagos y sus aportes de hospitalaria. No incluye datos de otras personas.</p>
      <p>El archivo contiene su RUT y otros datos personales: guárdelo en un lugar seguro y no lo comparta por canales abiertos. Cada descarga queda registrada con su fecha y hora.</p>
      <button type="button" onClick={downloadData} disabled={download.state === 'working'}>{download.state === 'working' ? 'Preparando su archivo…' : 'Descargar mis datos'}</button>
      <p role="status">{download.state === 'done' && 'Su archivo se descargó. Revise la carpeta de descargas de su dispositivo.'}{download.state === 'error' && download.message}</p>
    </div>}
    <div className="privacy-how" role="note">
      <strong>¿Cómo pedirlo?</strong>
      <p>Escríbanos a <a href={`mailto:${contactEmail}?subject=Solicitud%20sobre%20mis%20datos%20personales`}>{contactEmail}</a> indicando qué desea pedir. Le responderemos dentro del plazo que fija la ley. Para llevar sus datos consigo, use el botón «Descargar mis datos».</p>
      {onOpenProfile && <button type="button" className="secondary" onClick={onOpenProfile}>Revisar mis datos en Mi ficha</button>}
    </div>
  </section>
}
