package com.francisca.horario

import android.content.Context
import android.graphics.Color
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.time.DayOfWeek
import java.time.LocalDate

class Asignatura(val id: String, val nombre: String, val sala: String, val color: Int, val orden: Int)

/** Horario base por día de la semana más excepciones por fecha o rango. */
class Horario(json: JSONObject) {

    private class Bloque(val asignatura: String, val bloques: Set<Int>?)
    private class Excepcion(
        val desde: LocalDate,
        val hasta: LocalDate,
        val quitarTodo: Boolean,
        val quitar: List<Bloque>,
        val agregar: List<Bloque>,
    )

    val titulo: String = json.optString("titulo", "Horario")
    val franjas: List<String>
    val asignaturas = LinkedHashMap<String, Asignatura>()

    private val desde: LocalDate?
    private val hasta: LocalDate?
    private val semana = HashMap<DayOfWeek, List<Bloque>>()
    private val excepciones = ArrayList<Excepcion>()

    init {
        val v = json.optJSONObject("vigencia")
        desde = v?.optString("desde")?.takeIf { it.isNotEmpty() }?.let(LocalDate::parse)
        hasta = v?.optString("hasta")?.takeIf { it.isNotEmpty() }?.let(LocalDate::parse)

        val fr = json.getJSONArray("franjas")
        franjas = List(fr.length()) { fr.getString(it) }

        val asig = json.getJSONObject("asignaturas")
        var orden = 0
        asig.keys().forEach { id ->
            val a = asig.getJSONObject(id)
            asignaturas[id] = Asignatura(
                id,
                a.getString("nombre"),
                a.optString("sala", ""),
                colorSeguro(a.optString("color"), Color.LTGRAY),
                orden++,
            )
        }

        val sem = json.getJSONObject("semana")
        DIAS.forEachIndexed { i, clave ->
            semana[DayOfWeek.of(i + 1)] = bloques(sem.optJSONArray(clave))
        }

        val exc = json.optJSONArray("excepciones") ?: JSONArray()
        for (i in 0 until exc.length()) {
            val e = exc.getJSONObject(i)
            val d = LocalDate.parse(e.getString("desde"))
            val h = e.optString("hasta").takeIf { it.isNotEmpty() }?.let(LocalDate::parse) ?: d
            excepciones.add(
                Excepcion(d, h, e.optBoolean("quitarTodo"), bloques(e.optJSONArray("quitar")), bloques(e.optJSONArray("agregar")))
            )
        }
    }

    private fun bloques(arr: JSONArray?): List<Bloque> {
        if (arr == null) return emptyList()
        return List(arr.length()) { i ->
            val o = arr.getJSONObject(i)
            val b = o.optJSONArray("bloques")
            Bloque(o.getString("asignatura"), b?.let { x -> (0 until x.length()).map { x.getInt(it) }.toSet() })
        }
    }

    /** Una posición por franja, null si ese bloque está libre en esa fecha. */
    fun celdas(fecha: LocalDate): Array<Asignatura?> {
        val out = arrayOfNulls<Asignatura>(franjas.size)
        if ((desde != null && fecha < desde) || (hasta != null && fecha > hasta)) return out

        fun poner(b: Bloque) {
            val a = asignaturas[b.asignatura] ?: return
            for (i in out.indices) if (b.bloques == null || (i + 1) in b.bloques) out[i] = a
        }

        semana[fecha.dayOfWeek]?.forEach(::poner)
        for (e in excepciones) {
            if (fecha < e.desde || fecha > e.hasta) continue
            if (e.quitarTodo) out.fill(null)
            for (q in e.quitar) {
                for (i in out.indices) {
                    if (out[i]?.id == q.asignatura && (q.bloques == null || (i + 1) in q.bloques)) out[i] = null
                }
            }
            e.agregar.forEach(::poner)
        }
        return out
    }

    companion object {
        val DIAS = listOf("LUN", "MAR", "MIE", "JUE", "VIE", "SAB")
        private const val ARCHIVO = "horario.json"

        /** El domingo ya no queda ningún día visible de esa semana, así que muestra la siguiente. */
        fun lunesVisible(hoy: LocalDate): LocalDate =
            if (hoy.dayOfWeek == DayOfWeek.SUNDAY) hoy.plusDays(1)
            else hoy.minusDays((hoy.dayOfWeek.value - 1).toLong())

        fun archivoPropio(ctx: Context) = File(ctx.filesDir, ARCHIVO)

        fun cargar(ctx: Context): Horario {
            val propio = archivoPropio(ctx)
            if (propio.exists()) {
                try {
                    return Horario(JSONObject(propio.readText()))
                } catch (_: Exception) {
                    propio.delete()
                }
            }
            return Horario(JSONObject(ctx.assets.open(ARCHIVO).bufferedReader().use { it.readText() }))
        }

        fun colorSeguro(texto: String?, defecto: Int): Int =
            try {
                Color.parseColor(texto)
            } catch (_: Exception) {
                defecto
            }
    }
}
