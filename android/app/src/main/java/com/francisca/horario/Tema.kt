package com.francisca.horario

import android.content.Context
import android.graphics.Color
import org.json.JSONArray
import org.json.JSONObject

/** Tema actual, guardado con las mismas claves que temas.json. */
class Tema(val json: JSONObject) {
    fun color(clave: String): Int = Horario.colorSeguro(json.optString(clave), Color.GRAY)
    fun numero(clave: String, defecto: Int): Int = json.optInt(clave, defecto)
    fun bool(clave: String, defecto: Boolean): Boolean = json.optBoolean(clave, defecto)
    fun texto(clave: String, defecto: String = ""): String = json.optString(clave, defecto)

    fun colorDe(a: Asignatura): Int {
        val propio = json.optJSONObject("coloresAsignatura")?.optString(a.id)
        if (!propio.isNullOrEmpty()) return Horario.colorSeguro(propio, a.color)
        val paleta = json.optJSONArray("colores")
        if (paleta != null && a.orden < paleta.length()) return Horario.colorSeguro(paleta.getString(a.orden), a.color)
        return a.color
    }

    fun ponerColorAsignatura(id: String, hex: String) {
        val mapa = json.optJSONObject("coloresAsignatura") ?: JSONObject().also { json.put("coloresAsignatura", it) }
        mapa.put(id, hex)
    }

    companion object {
        private const val PREFS = "tema"
        private const val CLAVE = "actual"

        fun presets(ctx: Context): List<JSONObject> {
            val a = JSONArray(ctx.assets.open("temas.json").bufferedReader().use { it.readText() })
            return List(a.length()) { a.getJSONObject(it) }
        }

        fun actual(ctx: Context): Tema {
            val guardado = ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(CLAVE, null)
            return Tema(if (guardado != null) JSONObject(guardado) else presets(ctx).first())
        }

        fun guardar(ctx: Context, tema: Tema) {
            ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString(CLAVE, tema.json.toString()).apply()
        }

        fun aplicarPreset(actual: Tema, preset: JSONObject): Tema {
            val nuevo = JSONObject(preset.toString())
            for (k in listOf("mostrarSala", "resaltarHoy", "imagen", "negrita", "opacidadHoras", "escalaHoras")) {
                if (actual.json.has(k)) nuevo.put(k, actual.json.get(k))
            }
            return Tema(nuevo)
        }

        fun hex(color: Int) = String.format("#%06X", color and 0xFFFFFF)
    }
}
