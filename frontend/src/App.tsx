import { useEffect, useRef, useState } from 'react'
import './App.css'

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? ''

// ================= FUNCIONES AUXILIARES DE FECHA =================
// Extraen fecha y hora de cualquier formato de string ISO,
// sin depender de new Date() que falla con muchos formatos.

const MESES_ES = [
  'enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio',
  'julio', 'agosto', 'septiembre', 'octubre', 'noviembre', 'diciembre'
]

const DIAS_SEMANA_ES = [
  'domingo', 'lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado'
]

// Busca la primera hora HH:MM en el string (formato 24h)
function extraerHora(fechaISO: string): string {
  if (!fechaISO || typeof fechaISO !== 'string' || fechaISO === 'undefined') return 'Hora inválida'

  // Intento 1: T09:00 (ISO estándar)
  let match = fechaISO.match(/T(\d{1,2}):(\d{2})/)
  if (match) {
    return formatearHora12(parseInt(match[1], 10), match[2])
  }

  // Intento 2: 09:00 (solo hora, sin T)
  match = fechaISO.match(/(\d{1,2}):(\d{2})/)
  if (match) {
    return formatearHora12(parseInt(match[1], 10), match[2])
  }

  return 'Hora inválida'
}

function formatearHora12(hora24: number, minuto: string): string {
  const hora12 = hora24 % 12 || 12
  const ampm = hora24 < 12 ? 'AM' : 'PM'
  return `${hora12}:${minuto} ${ampm}`
}

// Busca la primera fecha YYYY-MM-DD en el string
function extraerFecha(fechaISO: string): string {
  if (!fechaISO || typeof fechaISO !== 'string' || fechaISO === 'undefined') return 'Fecha inválida'

  // Intento 1: YYYY-MM-DD (ISO estándar)
  let match = fechaISO.match(/(\d{4})-(\d{1,2})-(\d{1,2})/)
  if (match) {
    return formatearFechaDesdeNumeros(parseInt(match[1], 10), parseInt(match[2], 10), parseInt(match[3], 10))
  }

  // Intento 2: YYYY/MM/DD
  match = fechaISO.match(/(\d{4})\/(\d{1,2})\/(\d{1,2})/)
  if (match) {
    return formatearFechaDesdeNumeros(parseInt(match[1], 10), parseInt(match[2], 10), parseInt(match[3], 10))
  }

  return 'Fecha inválida'
}

function formatearFechaDesdeNumeros(año: number, mes: number, dia: number): string {
  const fecha = new Date(año, mes - 1, dia)
  const diaSemana = DIAS_SEMANA_ES[fecha.getDay()]
  return `${diaSemana}, ${dia} de ${MESES_ES[mes - 1]}`
}

function formatearHora(fechaISO: string): string {
  return extraerHora(fechaISO)
}

function formatearFecha(fechaISO: string): string {
  return extraerFecha(fechaISO)
}

type Vista = 'reservar' | 'citas'

interface HorarioDisponible {
  start: string
  end: string
  isAvailable: boolean
  durationMinutes: number
}

interface CitaCliente {
  start: string
  end: string
  clientName: string
}

function App() {
  // ================= ESTADO DE NAVEGACIÓN =================
  const [vistaActual, setVistaActual] = useState<Vista>('reservar')
  const temporizadorEmail = useRef<ReturnType<typeof setTimeout> | null>(null)

  useEffect(() => {
    return () => {
      if (temporizadorEmail.current) clearTimeout(temporizadorEmail.current)
    }
  }, [])

  // ================= ESTADOS: RESERVAR CITA =================
  const [fechaSeleccionada, setFechaSeleccionada] = useState<string>('')
  const [horariosDisponibles, setHorariosDisponibles] = useState<HorarioDisponible[]>([])
  const [horarioSeleccionado, setHorarioSeleccionado] = useState<string>('')

  const [nombre, setNombre] = useState('')
  const [email, setEmail] = useState('')
  const [emailValido, setEmailValido] = useState<boolean | null>(null)
  const [emailMensaje, setEmailMensaje] = useState<string>('')
  const [emailVerificando, setEmailVerificando] = useState<boolean>(false)
  const [enviandoCita, setEnviandoCita] = useState<boolean>(false)
  const [resultadoCita, setResultadoCita] = useState<string>('')

  // ================= ESTADOS: MIS CITAS =================
  const [emailMisCitas, setEmailMisCitas] = useState<string>('')
  const [citasMisCitas, setCitasMisCitas] = useState<CitaCliente[]>([])
  const [resultadoMisCitas, setResultadoMisCitas] = useState<string>('')

  // ================= FUNCIONES: NAVEGACIÓN =================

  function irAReservar() {
    setVistaActual('reservar')
    setResultadoCita('')
    setResultadoMisCitas('')
  }

  function irAMisCitas() {
    setVistaActual('citas')
    setResultadoCita('')
    setResultadoMisCitas('')
  }

  // ================= FUNCIONES: RESERVAR CITA =================

  async function consultarHorarios() {
    if (!fechaSeleccionada) {
      alert('Por favor selecciona una fecha primero')
      return
    }

    try {
      const respuesta = await fetch(
        `${API_BASE_URL}/api/appointments/available-slots?date=${fechaSeleccionada}`
      )
      const datos: HorarioDisponible[] = await respuesta.json()

      const soloDisponibles = datos.filter((slot) => slot.isAvailable)
      setHorariosDisponibles(soloDisponibles)
    } catch (error) {
      alert('Error al consultar horarios. ¿Está corriendo el backend?')
      console.error(error)
    }
  }

  function seleccionarHorario(start: string) {
    setHorarioSeleccionado(start)
    setResultadoCita('')
  }

  // ================= VALIDACIÓN DE EMAIL EN TIEMPO REAL =================
  async function validarEmail(emailAValidar: string) {
    if (!emailAValidar || !emailAValidar.includes('@')) {
      setEmailValido(null)
      setEmailMensaje('')
      return
    }

    setEmailVerificando(true)

    try {
      const respuesta = await fetch(
        `${API_BASE_URL}/api/appointments/validate-email?email=${encodeURIComponent(emailAValidar)}`
      )
      const datos = await respuesta.json()

      if (datos.valido) {
        setEmailValido(true)
        setEmailMensaje('')
      } else {
        setEmailValido(false)
        setEmailMensaje(datos.motivo || 'Correo no verificado.')
      }
    } catch {
      setEmailValido(false)
      setEmailMensaje('Error verificando el correo.')
    } finally {
      setEmailVerificando(false)
    }
  }

  function manejarCambioEmail(e: React.ChangeEvent<HTMLInputElement>) {
    const valor = e.target.value
    setEmail(valor)

    if (temporizadorEmail.current) clearTimeout(temporizadorEmail.current)

    temporizadorEmail.current = setTimeout(() => {
      temporizadorEmail.current = null
      void validarEmail(valor)
    }, 500)
  }

  async function confirmarCita() {
    if (!nombre || !email || !horarioSeleccionado) {
      alert('Por favor completa nombre y email')
      return
    }

    setEnviandoCita(true)

    try {
      const respuesta = await fetch(`${API_BASE_URL}/api/appointments`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({
          Start: horarioSeleccionado,
          ClientName: nombre,
          ClientEmail: email
        })
      })

      if (respuesta.ok) {
        const datos = await respuesta.json()
        setResultadoCita(`✅ Cita confirmada para ${nombre} el ${formatearFecha(datos.start)} a las ${formatearHora(datos.start)}`)
        setNombre('')
        setEmail('')
        setHorarioSeleccionado('')
        setHorariosDisponibles([])
        setFechaSeleccionada('')
      } else {
        const error = await respuesta.json()
        setResultadoCita(`❌ Error: ${error.error || 'No se pudo crear la cita'}`)
      }
    } catch (error) {
      setResultadoCita('❌ Error de conexión con el servidor')
      console.error(error)
    } finally {
      setEnviandoCita(false)
    }
  }

  function resetearReserva() {
    setFechaSeleccionada('')
    setHorariosDisponibles([])
    setHorarioSeleccionado('')
    setNombre('')
    setEmail('')
    setResultadoCita('')
  }

  // ================= FUNCIONES: MIS CITAS =================

  async function consultarMisCitas() {
    if (!emailMisCitas) {
      setResultadoMisCitas('Por favor ingresa tu email.')
      return
    }

    try {
      const respuesta = await fetch(
        `${API_BASE_URL}/api/appointments/by-email?email=${encodeURIComponent(emailMisCitas)}`
      )

      if (!respuesta.ok) {
        let mensajeError = `Error del servidor (${respuesta.status})`
        try {
          const texto = await respuesta.text()
          if (texto) {
            try {
              const error = JSON.parse(texto)
              mensajeError = error.error || mensajeError
            } catch {
              mensajeError = texto.length > 100 ? texto.substring(0, 100) + '...' : texto
            }
          }
        } catch {
          // Usar mensaje genérico
        }
        setResultadoMisCitas(`❌ ${mensajeError}`)
        setCitasMisCitas([])
        return
      }

      const datos: CitaCliente[] = await respuesta.json()
      setCitasMisCitas(datos)
      setResultadoMisCitas(datos.length === 0 ? 'No tienes citas registradas con este email.' : `${datos.length} cita(s) encontrada(s).`)
    } catch (error: unknown) {
      const mensaje = error instanceof Error
        ? error.message
        : 'Verifica que el servidor de la aplicación esté activo'
      setResultadoMisCitas(`❌ Error de conexión: ${mensaje}`)
      console.error(error)
    }
  }

  // ================= RENDERIZADO =================

  return (
    <div className="app-container">
      <header className="app-header">
        <h1>AppointmentApp</h1>
      </header>

      {/* ===================== NAVEGACIÓN PRINCIPAL ===================== */}
      <nav className="nav">
        <button
          className={`nav-btn ${vistaActual === 'reservar' ? 'active' : ''}`}
          onClick={irAReservar}
        >
          Reservar cita
        </button>
        <button
          className={`nav-btn ${vistaActual === 'citas' ? 'active' : ''}`}
          onClick={irAMisCitas}
        >
          Mis citas
        </button>
      </nav>

      {/* ===================== VISTA: RESERVAR CITA ===================== */}
      {vistaActual === 'reservar' && (
        <section className="section reservar-section">
          <h2>Reservar una cita nueva</h2>

          {/* Paso 1: Elegir fecha */}
          {!horarioSeleccionado && (
            <div className="step">
              <h3>Paso 1: Elige una fecha</h3>
              <div className="field-group">
                <input
                  type="date"
                  value={fechaSeleccionada}
                  onChange={(e) => setFechaSeleccionada(e.target.value)}
                  className="input-date"
                />
                <button
                  className="btn btn-primary"
                  onClick={consultarHorarios}
                  style={{ marginTop: 'var(--spacing)' }}
                >
                  Ver horarios disponibles
                </button>
              </div>
            </div>
          )}

          {/* Paso 2: Elegir horario */}
          {horariosDisponibles.length > 0 && !horarioSeleccionado && (
            <div className="step">
              <h3>Paso 2: Elige un horario disponible</h3>
              <p className="step-hint">
                Selecciona la hora que prefieras para tu cita:
              </p>
              <ul className="slots-list">
                {horariosDisponibles.map((slot) => {
                  const horaInicio = formatearHora(slot.start)
                  return (
                    <li
                      key={slot.start}
                      className={`slot-item ${horarioSeleccionado === slot.start ? 'selected' : ''}`}
                      onClick={() => seleccionarHorario(slot.start)}
                    >
                      {horaInicio}
                    </li>
                  )
                })}
              </ul>
            </div>
          )}

          {/* Paso 3: Formulario de nombre y email */}
          {horarioSeleccionado && (
            <div className="step form-card paso-confirmar">
              <h3>Paso 3: Confirma tu cita</h3>
              <p className="step-summary">
                Has seleccionado: <span className="highlight">{formatearHora(horarioSeleccionado)}</span>
              </p>

              <div className="field-group campo">
                <label className="field-label">Tu nombre:</label>
                <input
                  type="text"
                  value={nombre}
                  onChange={(e) => setNombre(e.target.value)}
                  placeholder="Ej: Juan Pérez"
                  className="input-text"
                />
              </div>

              <div className="field-group campo">
                <label className="field-label">Tu email:</label>
                <input
                  type="email"
                  value={email}
                  onChange={manejarCambioEmail}
                  placeholder="Ej: juan@email.com"
                  className={`input-text ${emailValido === false ? 'input-invalido' : ''}`}
                />
                {emailVerificando && (
                  <span className="email-status verificando">Verificando...</span>
                )}
                {emailValido === false && emailMensaje && (
                  <span className="email-status invalido">{emailMensaje}</span>
                )}
                {emailValido === true && (
                  <span className="email-status valido">✓ Correo válido</span>
                )}
              </div>

              <div className="button-group acciones">
                <button
                  className="btn btn-success"
                  onClick={confirmarCita}
                  disabled={emailValido !== true || enviandoCita}
                >
                  {enviandoCita ? 'Enviando...' : 'Confirmar cita'}
                </button>
                <button
                  className="btn btn-secondary"
                  onClick={resetearReserva}
                  disabled={enviandoCita}
                >
                  Cambiar horario
                </button>
              </div>

              {resultadoCita && (
                <div
                  className={`alert ${resultadoCita.startsWith('✅') ? 'alert-success' : 'alert-error'}`}
                >
                  {resultadoCita}
                </div>
              )}
            </div>
          )}
        </section>
      )}

      {/* ===================== VISTA: MIS CITAS ===================== */}
      {vistaActual === 'citas' && (
        <section className="section citas-section">
          <h2>Mis citas</h2>

          <div className="field-group">
            <input
              type="email"
              value={emailMisCitas}
              onChange={(e) => setEmailMisCitas(e.target.value)}
              placeholder="Ingresa tu email (ej. juan@email.com)"
              className="input-text"
            />
            <button
              className="btn btn-primary"
              onClick={consultarMisCitas}
              style={{ marginTop: 'var(--spacing)' }}
            >
              Consultar mis citas
            </button>
          </div>

          {resultadoMisCitas && (
            <div
              className={`alert ${resultadoMisCitas.startsWith('❌') ? 'alert-error' : 'alert-success'}`}
            >
              {resultadoMisCitas}
            </div>
          )}

          {citasMisCitas.length > 0 && (
            <div className="citas-lista">
              <h3>Tus citas:</h3>
              <ul className="citas-list">
                {citasMisCitas.map((cita, index) => (
                  <li
                    key={`cita-${index}`}
                    className="cita-item"
                  >
                    <div className="cita-info">
                      <strong>{formatearFecha(cita.start)}</strong>
                      <span className="cita-hora">{formatearHora(cita.start)}</span>
                    </div>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </section>
      )}
    </div>
  )
}

export default App
