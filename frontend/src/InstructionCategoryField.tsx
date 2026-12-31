import { useEffect, useState } from 'react'
import { BASE_INSTRUCTION_CATEGORIES } from './api/instructionCategories'
import './lodgeInstruction.css'

const CREATE = '__nueva__'

/** Categoría de la instrucción: se elige de la lista del Taller o se crea una nueva al guardar la sesión. */
export default function InstructionCategoryField({ categories, value, onChange }: { categories: string[]; value: string; onChange: (value: string) => void }) {
  const [asked, setAsked] = useState(false)
  useEffect(() => setAsked(false), [categories])
  const creating = asked || (value !== '' && !categories.includes(value))
  return <>
    <label className="lodge-instruction-topic"><span>Categoría</span><select required value={creating ? CREATE : value} onChange={event => { const create = event.target.value === CREATE; setAsked(create); onChange(create ? '' : event.target.value) }}>
      <option value="" disabled>Seleccione una categoría</option>
      {categories.map(item => <option key={item} value={item}>{item}</option>)}
      <option value={CREATE}>+ Crear nueva categoría…</option>
    </select>{!creating && BASE_INSTRUCTION_CATEGORIES[value] && <small>{BASE_INSTRUCTION_CATEGORIES[value]}</small>}</label>
    {creating && <label className="lodge-instruction-topic"><span>Nombre de la nueva categoría</span><input required autoFocus maxLength={80} value={value} onChange={event => { setAsked(true); onChange(event.target.value) }} placeholder="Ejemplo: Oratoria" /><small>Quedará en la lista para las próximas instrucciones de nuestro Taller.</small></label>}
  </>
}
