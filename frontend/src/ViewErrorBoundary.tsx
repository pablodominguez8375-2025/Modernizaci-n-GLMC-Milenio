import { Component, type ErrorInfo, type ReactNode } from 'react'
import './staleBundleReload'

/** Un archivo de pantalla que ya no existe porque la plataforma se actualizó mientras la página estaba abierta. */
export function isStaleBundleError(error: unknown): boolean {
  const text = error instanceof Error ? `${error.name} ${error.message}` : String(error ?? '')
  return /dynamically imported module|Importing a module script failed|ChunkLoadError|Loading chunk|error loading dynamically/i.test(text)
}

type Props = { children: ReactNode; resetKey?: string; onGoHome?: () => void }
type State = { error: Error | null }

/**
 * Evita la pantalla en blanco: si una pantalla falla al mostrarse o su archivo ya no existe tras una actualización,
 * se muestra un mensaje con «Recargar» y «Volver al inicio» en vez de dejar la aplicación inutilizable.
 */
export default class ViewErrorBoundary extends Component<Props, State> {
  state: State = { error: null }

  static getDerivedStateFromError(error: Error): State { return { error } }

  componentDidCatch(error: Error, info: ErrorInfo) { console.error('Pantalla con error', error, info.componentStack) }

  componentDidUpdate(previous: Props) {
    if (this.state.error && previous.resetKey !== this.props.resetKey) this.setState({ error: null })
  }

  render() {
    const { error } = this.state
    if (!error) return this.props.children
    const stale = isStaleBundleError(error)
    return <section className="panel" role="alert">
      <h2>{stale ? 'La plataforma se actualizó' : 'No pudimos mostrar esta pantalla'}</h2>
      <p>{stale
        ? 'Hay una versión nueva. Recargue la página para continuar; su sesión se mantiene.'
        : 'Ocurrió un error al abrir esta pantalla. Puede recargar la página o volver al inicio.'}</p>
      {!stale && <p><small>Detalle técnico: {error.message || error.name}</small></p>}
      <p>
        <button type="button" className="action-trigger" onClick={() => window.location.reload()}>Recargar</button>{' '}
        {this.props.onGoHome && <button type="button" className="action-trigger secondary" onClick={() => { this.setState({ error: null }); this.props.onGoHome?.() }}>Volver al inicio</button>}
      </p>
    </section>
  }
}
