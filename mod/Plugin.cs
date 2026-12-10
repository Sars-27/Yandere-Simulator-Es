using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace YandereIdioma
{
	[BepInPlugin("yandere.idioma", "Yandere Idioma (Español)", "1.0.0")]
	[BepInDependency("gravydevsupreme.xunity.autotranslator", BepInDependency.DependencyFlags.SoftDependency)]
	public class Plugin : BaseUnityPlugin
	{
		internal static ManualLogSource Log;

		internal static ConfigEntry<string> Idioma;

		internal static ConfigEntry<bool> Diagnostico;

		internal static ConfigEntry<bool> TraduccionEnLinea;

		private float _nextSync;

		internal static bool EsEspanol => !string.Equals(Idioma.Value, "en", StringComparison.OrdinalIgnoreCase);

		private void Awake()
		{
			Log = Logger;
			Idioma = Config.Bind("General", "Idioma", "es", "Idioma del juego: es = Español, en = English. También se cambia desde Opciones > Juego > Idioma.");
			Diagnostico = Config.Bind("General", "Diagnostico", defaultValue: false, "Escribe en el log la estructura del menú de opciones (para depurar).");
			TraduccionEnLinea = Config.Bind("General", "TraduccionEnLinea", defaultValue: false, "Traduce en línea (Google/Bing vía XUnity) las frases que no están en los archivos. Desactivado: solo se usan las traducciones incluidas y las frases que faltan se anotan en BepInEx/Faltantes_es.txt.");
			Harmony harmony = new Harmony("yandere.idioma");
			harmony.PatchAll(typeof(SettingsPatches));
			Diccionario.Cargar(Path.Combine(Paths.BepInExRootPath, "Translation/es/Text"));
			harmony.PatchAll(typeof(EtiquetasPatches));
			try
			{
				harmony.PatchAll(typeof(GraficaPatches));
			}
			catch (Exception ex)
			{
				Log.LogWarning("No se pudo traducir la gráfica de reputación: " + ex.Message);
			}
			Log.LogInfo("Yandere Idioma cargado. Idioma actual: " + Idioma.Value);
		}

		private void Update()
		{
			Diccionario.ProcesarCola();
			if (!(Time.unscaledTime < _nextSync))
			{
				_nextSync = Time.unscaledTime + 1f;
				Traductor.Sincronizar(EsEspanol);
			}
		}

		internal static void CambiarIdioma()
		{
			Idioma.Value = (EsEspanol ? "en" : "es");
			Traductor.Sincronizar(EsEspanol);
			EtiquetasPatches.Reaplicar(EsEspanol);
			Log.LogInfo("Idioma cambiado a: " + Idioma.Value);
		}
	}
	internal static class Traductor
	{
		private static Type _tipo;

		private static FieldInfo _current;

		private static FieldInfo _modo;

		private static MethodInfo _toggle;

		private static bool _buscado;

		private static bool Preparar()
		{
			if (_buscado)
			{
				return _tipo != null;
			}
			_buscado = true;
			_tipo = (from a in AppDomain.CurrentDomain.GetAssemblies()
				select a.GetType("XUnity.AutoTranslator.Plugin.Core.AutoTranslationPlugin", throwOnError: false)).FirstOrDefault((Type t) => t != null);
			if (_tipo == null)
			{
				Plugin.Log.LogWarning("No se encontró XUnity.AutoTranslator.");
				return false;
			}
			_current = _tipo.GetField("Current", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			_modo = _tipo.GetField("_isInTranslatedMode", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			_toggle = _tipo.GetMethod("ToggleTranslation", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (_current == null || _modo == null || _toggle == null)
			{
				Plugin.Log.LogWarning("La versión de XUnity.AutoTranslator no es compatible con el cambio de idioma.");
				_tipo = null;
				return false;
			}
			return true;
		}

		// --- Traducción automática de respaldo (API pública de XUnity, usada por reflexión) ---
		private static bool _apiBuscada;
		private static PropertyInfo _default;
		private static MethodInfo _translateAsync;
		private static Type _tipoResultado;
		private static PropertyInfo _exito;
		private static PropertyInfo _texto;

		private static Type BuscarTipo(string nombre)
		{
			return (from a in AppDomain.CurrentDomain.GetAssemblies()
				select a.GetType(nombre, throwOnError: false)).FirstOrDefault((Type t) => t != null);
		}

		private static bool PrepararApi()
		{
			if (_apiBuscada)
			{
				return _translateAsync != null;
			}
			_apiBuscada = true;
			Type auto = BuscarTipo("XUnity.AutoTranslator.Plugin.Core.AutoTranslator");
			Type itr = BuscarTipo("XUnity.AutoTranslator.Plugin.Core.ITranslator");
			_tipoResultado = BuscarTipo("XUnity.AutoTranslator.Plugin.Core.TranslationResult");
			if (auto == null || itr == null || _tipoResultado == null)
			{
				return false;
			}
			_default = auto.GetProperty("Default", BindingFlags.Static | BindingFlags.Public);
			Type accion = typeof(Action<>).MakeGenericType(_tipoResultado);
			_translateAsync = itr.GetMethod("TranslateAsync", new Type[2] { typeof(string), accion });
			_exito = _tipoResultado.GetProperty("Succeeded");
			_texto = _tipoResultado.GetProperty("TranslatedText");
			if (_default == null || _translateAsync == null || _exito == null || _texto == null)
			{
				Plugin.Log.LogWarning("La versión de XUnity.AutoTranslator no tiene la API de traducción esperada.");
				_translateAsync = null;
				return false;
			}
			return true;
		}

		private sealed class Respuesta<T>
		{
			public Action<string> Listo;

			public void Recibir(T r)
			{
				string texto = null;
				try
				{
					if (r != null && (bool)_exito.GetValue(r, null))
					{
						texto = (string)_texto.GetValue(r, null);
					}
				}
				catch
				{
				}
				Listo(texto);
			}
		}

		/// Pide a XUnity una traducción. Devuelve false si no se pudo pedir (el callback no se llamará).
		public static bool PedirTraduccion(string texto, Action<string> listo)
		{
			try
			{
				if (!PrepararApi())
				{
					return false;
				}
				object traductor = _default.GetValue(null, null);
				if (traductor == null)
				{
					return false;
				}
				Type tipoRespuesta = typeof(Respuesta<>).MakeGenericType(_tipoResultado);
				object respuesta = Activator.CreateInstance(tipoRespuesta);
				tipoRespuesta.GetField("Listo").SetValue(respuesta, listo);
				Delegate callback = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(_tipoResultado), respuesta, tipoRespuesta.GetMethod("Recibir"));
				_translateAsync.Invoke(traductor, new object[2] { texto, callback });
				return true;
			}
			catch (Exception ex)
			{
				Plugin.Log.LogWarning("Respaldo automático no disponible: " + (ex.InnerException ?? ex).Message);
				return false;
			}
		}

		public static void Sincronizar(bool espanol)
		{
			try
			{
				if (Preparar())
				{
					object value = _current.GetValue(null);
					if (value != null && (bool)_modo.GetValue(value) != espanol)
					{
						_toggle.Invoke(value, null);
					}
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Error al cambiar idioma: " + ex);
			}
		}
	}
	[HarmonyPatch]
	internal static class SettingsPatches
	{
		private const int MenuJuego = 3;

		private static readonly Dictionary<NewSettingsScript, UILabel> Valores = new Dictionary<NewSettingsScript, UILabel>();

		private static readonly Dictionary<NewSettingsScript, int> Filas = new Dictionary<NewSettingsScript, int>();

		[HarmonyPostfix]
		[HarmonyPatch(typeof(NewSettingsScript), "Start")]
		private static void StartPostfix(NewSettingsScript __instance)
		{
			try
			{
				CrearFila(__instance);
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("No se pudo agregar la opción Idioma: " + ex);
			}
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(NewSettingsScript), "UpdateLabels")]
		private static void UpdateLabelsPostfix(NewSettingsScript __instance)
		{
			RefrescarTexto(__instance);
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(NewSettingsScript), "Update")]
		private static void UpdatePostfix(NewSettingsScript __instance)
		{
			if (!Filas.TryGetValue(__instance, out var value))
			{
				return;
			}
			if (__instance.Menu == 3 && __instance.Selection == value && !__instance.Transition && !(__instance.NewTitleScreen == null) && !(__instance.NewTitleScreen.Speed <= 2f) && !(__instance.Cursor == null) && __instance.Cursor.alpha == 1f && __instance.Panel != null && __instance.Panel.Length > 3 && __instance.Panel[3].alpha == 1f)
			{
				InputManagerScript inputManager = __instance.NewTitleScreen.InputManager;
				if (inputManager != null && (inputManager.TappedLeft || inputManager.TappedRight))
				{
					Plugin.CambiarIdioma();
					RefrescarTexto(__instance);
				}
			}
		}

		private static void RefrescarTexto(NewSettingsScript s)
		{
			if (Valores.TryGetValue(s, out var value) && value != null)
			{
				value.text = (Plugin.EsEspanol ? "Español" : "English");
			}
		}

		private static void CrearFila(NewSettingsScript s)
		{
			if (s.Panel == null || s.Panel.Length <= 3 || s.Labels == null || s.Limit == null || s.Limit.Length <= 3)
			{
				return;
			}
			Transform panel = s.Panel[3].transform;
			List<UILabel> list = (from l in s.Labels
				where l != null && l.transform.IsChildOf(panel)
				orderby panel.InverseTransformPoint(l.transform.position).y descending
				select l).ToList();
			if (Plugin.Diagnostico.Value && !Filas.ContainsKey(s))
			{
				Diagnosticar(s, panel, list);
			}
			if (list.Count < 2)
			{
				Plugin.Log.LogWarning("Panel de Juego no reconocido; no se agregó Idioma.");
				return;
			}
			if (Filas.ContainsKey(s) && Valores.TryGetValue(s, out var value) && value != null)
			{
				RefrescarTexto(s);
				return;
			}
			UILabel ultimo = list[list.Count - 1];
			UILabel uILabel = list[list.Count - 2];
			Transform vUlt = ultimo.transform;
			Transform transform = uILabel.transform;
			Vector3 vector = vUlt.localPosition - transform.localPosition;
			GameObject gameObject = UnityEngine.Object.Instantiate(vUlt.gameObject, vUlt.parent, worldPositionStays: false);
			gameObject.name = "Idioma (valor)";
			gameObject.transform.localPosition = vUlt.localPosition + vector;
			gameObject.transform.localRotation = vUlt.localRotation;
			gameObject.transform.localScale = vUlt.localScale;
			UILabel component = gameObject.GetComponent<UILabel>();
			UILabel uILabel2 = (from l in vUlt.parent.GetComponentsInChildren<UILabel>(includeInactive: true)
				where l.transform.parent == vUlt.parent && l != ultimo && !s.Labels.Contains(l) && Mathf.Abs(l.transform.localPosition.y - vUlt.localPosition.y) < 1f
				orderby l.transform.localPosition.x
				select l).FirstOrDefault();
			if (uILabel2 != null)
			{
				GameObject gameObject2 = UnityEngine.Object.Instantiate(uILabel2.gameObject, uILabel2.transform.parent, worldPositionStays: false);
				gameObject2.name = "Idioma (titulo)";
				gameObject2.transform.localPosition = uILabel2.transform.localPosition + vector;
				gameObject2.transform.localRotation = uILabel2.transform.localRotation;
				gameObject2.transform.localScale = uILabel2.transform.localScale;
				gameObject2.GetComponent<UILabel>().text = "Language";
			}
			else
			{
				Plugin.Log.LogWarning("No se encontró el título de la última fila; la opción Idioma queda sin título.");
			}
			Valores[s] = component;
			s.Limit[3]++;
			Filas[s] = s.Limit[3];
			RefrescarTexto(s);
			Plugin.Log.LogInfo($"Opción Idioma agregada como fila {Filas[s]} del menú Juego.");
		}

		private static void Diagnosticar(NewSettingsScript s, Transform panel, List<UILabel> enPanel)
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine(string.Format("[Diagnóstico] NewSettingsScript en '{0}', SchoolScene={1}, Limit=[{2}]", s.gameObject.scene.name, s.SchoolScene, string.Join(",", s.Limit.Select((int x) => x.ToString()).ToArray())));
			stringBuilder.AppendLine("Etiquetas de valor en panel Juego: " + string.Join(", ", enPanel.Select((UILabel l) => Array.IndexOf(s.Labels, l) + ":" + l.name).ToArray()));
			for (int num = 0; num < s.Panel.Length; num++)
			{
				if (s.Panel[num] != null)
				{
					Volcar(s.Panel[num].transform, 0, stringBuilder);
				}
			}
			Plugin.Log.LogInfo(stringBuilder.ToString());
		}

		private static void Volcar(Transform t, int nivel, StringBuilder sb)
		{
			if (nivel <= 6)
			{
				UILabel component = t.GetComponent<UILabel>();
				sb.AppendLine(new string(' ', nivel * 2) + t.name + " pos=" + t.localPosition.ToString() + ((component != null) ? (" label='" + component.text + "'") : "") + (t.gameObject.activeSelf ? "" : " (inactivo)"));
				for (int i = 0; i < t.childCount; i++)
				{
					Volcar(t.GetChild(i), nivel + 1, sb);
				}
			}
		}
	}
	internal static class Diccionario
	{
		private static readonly Dictionary<string, string> Exactas = new Dictionary<string, string>(StringComparer.Ordinal);

		private static readonly List<KeyValuePair<Regex, string>> Patrones = new List<KeyValuePair<Regex, string>>();

		private static readonly HashSet<string> SinTraduccion = new HashSet<string>(StringComparer.Ordinal);

		private static readonly HashSet<string> Traducciones = new HashSet<string>(StringComparer.Ordinal);

		private static readonly HashSet<string> Pendientes = new HashSet<string>(StringComparer.Ordinal);

		private static readonly HashSet<string> Registradas = new HashSet<string>(StringComparer.Ordinal);

		private static string _archivoFaltantes;

		public static void Cargar(string carpeta)
		{
			if (!Directory.Exists(carpeta))
			{
				Plugin.Log.LogWarning("No existe la carpeta de traducciones: " + carpeta);
				return;
			}
			List<string> list = new List<string>(Directory.GetFiles(carpeta, "*.txt"));
			list.Sort((string a, string b) => Prioridad(a).CompareTo(Prioridad(b)));
			foreach (string item in list)
			{
				if (Path.GetFileName(item).StartsWith("_") && !Path.GetFileName(item).StartsWith("_AutoGenerated"))
				{
					continue;
				}
				List<KeyValuePair<Regex, string>> list2 = new List<KeyValuePair<Regex, string>>();
				string[] array = File.ReadAllLines(item, Encoding.UTF8);
				for (int num = 0; num < array.Length; num++)
				{
					string text = array[num].TrimStart(new char[1] { '\ufeff' });
					if (text.Length == 0 || text.StartsWith("//"))
					{
						continue;
					}
					int num2 = BuscarIgual(text);
					if (num2 <= 0)
					{
						continue;
					}
					string text2 = text.Substring(0, num2);
					string s = text.Substring(num2 + 1);
					if (text2.StartsWith("r:\"") && text2.EndsWith("\""))
					{
						try
						{
							list2.Add(new KeyValuePair<Regex, string>(new Regex(text2.Substring(3, text2.Length - 4), RegexOptions.Compiled) /* el patrón se usa tal cual: \d, \+ y \= son sintaxis de regex */, Desescapar(s)));
						}
						catch (Exception ex)
						{
							Plugin.Log.LogWarning("Patrón inválido en " + Path.GetFileName(item) + ": " + text2 + " (" + ex.Message + ")");
						}
					}
					else if (!text2.StartsWith("sr:"))
					{
						text2 = Desescapar(text2);
						s = Desescapar(s);
						if (s.Length != 0)
						{
							Exactas[text2] = s;
						}
					}
				}
				// Dentro de un archivo se prueba primero el patrón con más texto fijo: así
				// "(.+?) will never have Senpai." no se come "X is arrested... She will never have Senpai."
				// OrderByDescending es estable: con igual especificidad se respeta el orden del archivo.
				Patrones.InsertRange(0, list2.OrderByDescending((KeyValuePair<Regex, string> p) => TextoFijo(p.Key.ToString())));
			}
			foreach (string value in Exactas.Values)
			{
				Traducciones.Add(value);
			}
			Plugin.Log.LogInfo($"Diccionario cargado: {Exactas.Count} frases y {Patrones.Count} patrones.");
		}

		private static readonly Regex PartesVariables = new Regex(@"\((?:\?:)?[^()]*\)|[\\^$]", RegexOptions.Compiled);

		private static int TextoFijo(string patron)
		{
			return PartesVariables.Replace(patron, "").Length;
		}

		private static int Prioridad(string f)
		{
			string fileName = Path.GetFileName(f);
			if (fileName.StartsWith("_AutoGenerated"))
			{
				return 0;
			}
			if (fileName.StartsWith("Traduccion_previa"))
			{
				return 1;
			}
			if (fileName == "Interfaz.txt")
			{
				return 4;
			}
			if (fileName == "Plantillas.txt")
			{
				return 3;
			}
			return 2;
		}

		private static int BuscarIgual(string l)
		{
			for (int i = 0; i < l.Length; i++)
			{
				if (l[i] == '\\')
				{
					i++;
				}
				else if (l[i] == '=')
				{
					return i;
				}
			}
			return -1;
		}

		private static string Desescapar(string s)
		{
			if (s.IndexOf('\\') < 0)
			{
				return s;
			}
			StringBuilder stringBuilder = new StringBuilder(s.Length);
			for (int i = 0; i < s.Length; i++)
			{
				char c = s[i];
				if (c == '\\' && i + 1 < s.Length)
				{
					char c2 = s[++i];
					switch (c2)
					{
					case 'n':
						stringBuilder.Append('\n');
						break;
					case 'r':
						stringBuilder.Append('\r');
						break;
					case 't':
						stringBuilder.Append('\t');
						break;
					default:
						stringBuilder.Append(c2);
						break;
					}
				}
				else
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		private static void RegistrarFaltante(string nucleo)
		{
			if (!Registradas.Add(nucleo))
			{
				return;
			}
			try
			{
				if (_archivoFaltantes == null)
				{
					_archivoFaltantes = Path.Combine(Paths.BepInExRootPath, "Faltantes_es.txt");
				}
				File.AppendAllText(_archivoFaltantes, nucleo.Replace("\r", "").Replace("\n", "\\n") + "\n", Encoding.UTF8);
			}
			catch
			{
			}
		}

		// Cola de espera: un texto solo se registra/pide si se queda igual 0,7 s
		// (así no se mandan los pedazos de los textos que aparecen letra por letra).
		private static readonly Dictionary<UILabel, KeyValuePair<string, float>> Cola = new Dictionary<UILabel, KeyValuePair<string, float>>();

		public static void PedirAutomatico(string original, UILabel label)
		{
			if (label == null) return;
			Cola[label] = new KeyValuePair<string, float>(original, Time.unscaledTime);
		}

		public static void ProcesarCola()
		{
			if (Cola.Count == 0) return;
			float ahora = Time.unscaledTime;
			List<UILabel> listas = null;
			foreach (var kv in Cola)
			{
				if (kv.Key == null || ahora - kv.Value.Value >= 0.7f)
				{
					(listas ?? (listas = new List<UILabel>())).Add(kv.Key);
				}
			}
			if (listas == null) return;
			foreach (var l in listas)
			{
				var item = Cola[l];
				Cola.Remove(l);
				// Si la etiqueta cambió mientras esperábamos, era un texto en movimiento: se descarta.
				if (l == null || !Plugin.EsEspanol || l.text != item.Key) continue;
				PedirAhora(item.Key, l);
			}
		}

		private static void PedirAhora(string original, UILabel label)
		{
			string nucleo = original.Trim();
			if (nucleo.Length < 3 || !Regex.IsMatch(nucleo, "[A-Za-z]{2}") || EsTraduccion(nucleo))
			{
				return;
			}
			RegistrarFaltante(nucleo);
			if (!Plugin.TraduccionEnLinea.Value)
			{
				return;
			}
			if (!Pendientes.Add(nucleo))
			{
				return;
			}
			if (!Traductor.PedirTraduccion(nucleo, (string traducida) =>
			{
				Pendientes.Remove(nucleo);
				if (string.IsNullOrEmpty(traducida))
				{
					return;
				}
				string text = traducida;
				if (char.IsUpper(nucleo[0]) && char.IsLower(text[0]))
				{
					text = char.ToUpper(text[0]) + text.Substring(1);
				}
				Exactas[nucleo] = text;
				Traducciones.Add(text);
				SinTraduccion.Remove(nucleo);
				if (label != null && Plugin.EsEspanol && label.text == original)
				{
					label.text = original;
				}
			}))
			{
				Pendientes.Remove(nucleo);
			}
		}

		public static bool EsTraduccion(string s)
		{
			if (s != null)
			{
				return Traducciones.Contains(s.Trim());
			}
			return false;
		}

		// $$ (signo $), ${N} (grupo N, sin ambigüedad con dígitos que siguen) o $N.
		private static readonly Regex Referencia = new Regex(@"\$\$|\$\{(\d+)\}|\$(\d+)", RegexOptions.Compiled);

		/// Como Match.Result, pero cada parte insertada ($1, ${1}…) también se traduce si está en el diccionario
		/// (nombres de clubes, objetos, temas…). Los nombres de personas y los números quedan igual.
		private static string Expandir(Match m, string plantilla)
		{
			return Referencia.Replace(plantilla, (Match r) =>
			{
				string digitos;
				string resto = "";
				int n;
				if (r.Groups[1].Success)
				{
					if (!int.TryParse(r.Groups[1].Value, out n) || n >= m.Groups.Count)
					{
						return "";
					}
				}
				else if (r.Groups[2].Success)
				{
					digitos = r.Groups[2].Value;
					while (!int.TryParse(digitos, out n) || n >= m.Groups.Count)
					{
						if (digitos.Length <= 1)
						{
							return r.Value;
						}
						resto = digitos[digitos.Length - 1] + resto;
						digitos = digitos.Substring(0, digitos.Length - 1);
					}
				}
				else
				{
					return "$";
				}
				string parte = m.Groups[n].Value;
				string nucleo = parte.Trim();
				string t;
				if (nucleo.Length > 1 && BuscarParte(nucleo, out t))
				{
					parte = parte.Replace(nucleo, t);
				}
				return parte + resto;
			});
		}

		/// Busca una parte insertada en el diccionario. Si el juego la escribe en minúsculas
		/// ("cats", "video games"), prueba con mayúscula inicial y devuelve la traducción en minúsculas.
		private static bool BuscarParte(string nucleo, out string t)
		{
			if (Exactas.TryGetValue(nucleo, out t))
			{
				return true;
			}
			if (!char.IsLower(nucleo[0]))
			{
				return false;
			}
			string capital = char.ToUpper(nucleo[0]) + nucleo.Substring(1);
			string titulo = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(nucleo);
			if (Exactas.TryGetValue(capital, out t) || Exactas.TryGetValue(titulo, out t))
			{
				if (t.Length > 1 && !char.IsUpper(t[1]))
				{
					t = char.ToLower(t[0]) + t.Substring(1);
				}
				return true;
			}
			return false;
		}

		private static readonly Regex Espacios = new Regex(@"[\s@]+", RegexOptions.Compiled);

		/// Los textos de tutoriales usan "@@" para separar párrafos y el juego a veces los cambia por
		/// saltos de línea antes de mostrarlos: se comparan sin tener en cuenta espacios, saltos ni "@".
		private static string Normalizar(string s)
		{
			return Espacios.Replace(s, " ").Trim();
		}

		private static Dictionary<string, string> _normalizadas;

		private static bool BuscarNormalizada(string text, out string value)
		{
			value = null;
			if (text.IndexOf('@') < 0 && text.IndexOf('\n') < 0)
			{
				return false;
			}
			if (_normalizadas == null)
			{
				_normalizadas = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (KeyValuePair<string, string> e in Exactas)
				{
					if (e.Key.IndexOf('@') >= 0 || e.Key.IndexOf('\n') >= 0)
					{
						_normalizadas[Normalizar(e.Key)] = e.Value;
					}
				}
			}
			return _normalizadas.TryGetValue(Normalizar(text), out value);
		}

		private static string Buscar(string text)
		{
			if (!Exactas.TryGetValue(text, out var value) && text.IndexOf('\r') >= 0)
			{
				Exactas.TryGetValue(text.Replace("\r", ""), out value);
			}
			if (value == null)
			{
				BuscarNormalizada(text, out value);
			}
			if (value == null)
			{
				foreach (KeyValuePair<Regex, string> patrone in Patrones)
				{
					Match match = patrone.Key.Match(text);
					if (match.Success && match.Index == 0 && match.Length == text.Length)
					{
						value = Expandir(match, patrone.Value);
						Traducciones.Add(value);
						break;
					}
				}
			}
			return value;
		}

		/// Algunas pantallas juntan muchas frases en un solo texto (p. ej. las estadísticas del modo 1980:
		/// "Rival #1: …\n<detalle>\n\nRival #2: …"). Si el bloque entero no está en el diccionario,
		/// se traduce cada línea por separado, conservando sus espacios. Devuelve null si ninguna línea cambió.
		private static readonly Dictionary<string, string> CachePorLineas = new Dictionary<string, string>(StringComparer.Ordinal);

		private static string TraducirPorLineas(string text)
		{
			if (CachePorLineas.TryGetValue(text, out var guardado))
			{
				return guardado;
			}
			string[] lineas = text.Split('\n');
			bool alguna = false;
			for (int k = 0; k < lineas.Length; k++)
			{
				string l = lineas[k];
				int a = 0;
				int b = l.Length;
				while (a < b && char.IsWhiteSpace(l[a])) a++;
				while (b > a && char.IsWhiteSpace(l[b - 1])) b--;
				if (a == b) continue;
				string t = Buscar(l.Substring(a, b - a));
				if (t != null)
				{
					lineas[k] = l.Substring(0, a) + t + l.Substring(b);
					alguna = true;
				}
			}
			string unido = alguna ? string.Join("\n", lineas) : null;
			if (unido != null)
			{
				Traducciones.Add(unido);
			}
			if (CachePorLineas.Count > 2000)
			{
				CachePorLineas.Clear();
			}
			CachePorLineas[text] = unido;
			return unido;
		}

		public static bool Traducir(string original, out string traducido)
		{
			traducido = null;
			if (string.IsNullOrEmpty(original))
			{
				return false;
			}
			int i = 0;
			int num;
			for (num = original.Length; i < num && char.IsWhiteSpace(original[i]); i++)
			{
			}
			while (num > i && char.IsWhiteSpace(original[num - 1]))
			{
				num--;
			}
			if (i == num)
			{
				return false;
			}
			string text = original.Substring(i, num - i);
			if (SinTraduccion.Contains(text))
			{
				return false;
			}
			string value = Buscar(text);
			if (value == null && text.IndexOf('\n') >= 0)
			{
				value = TraducirPorLineas(text);
			}
			if (value == null)
			{
				if (SinTraduccion.Count < 20000)
				{
					SinTraduccion.Add(text);
				}
				return false;
			}
			traducido = original.Substring(0, i) + value + original.Substring(num);
			return true;
		}
	}
	// La gráfica de reputación (RadarChart, en Assembly-CSharp-firstpass) no usa UILabel:
	// dibuja cada letra con la fuente en drawText. Se traduce el texto justo antes de dibujarlo.
	[HarmonyPatch]
	internal static class GraficaPatches
	{
		private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();

		private static MethodBase TargetMethod()
		{
			Type tipo = AccessTools.TypeByName("RadarChart") ?? throw new Exception("no existe la clase RadarChart");
			return AccessTools.Method(tipo, "drawText") ?? throw new Exception("no existe RadarChart.drawText");
		}

		private static void Prefix(ref string text, Font font)
		{
			if (!Plugin.EsEspanol || string.IsNullOrEmpty(text))
			{
				return;
			}
			try
			{
				if (!Cache.TryGetValue(text, out var traducido))
				{
					traducido = Diccionario.Traducir(text, out var t) ? t : null;
					Cache[text] = traducido;
				}
				if (traducido != null)
				{
					// Las fuentes dinámicas solo tienen las letras pedidas: sin esto faltarían letras nuevas.
					font?.RequestCharactersInTexture(traducido);
					text = traducido;
				}
			}
			catch
			{
			}
		}
	}

	[HarmonyPatch]
	internal static class EtiquetasPatches
	{
		private static readonly ConditionalWeakTable<UILabel, string[]> Originales = new ConditionalWeakTable<UILabel, string[]>();

		private static readonly List<WeakReference> Vivas = new List<WeakReference>();

		internal static bool Desactivado;

		[HarmonyPrefix]
		[HarmonyPatch(typeof(UILabel), "text", MethodType.Setter)]
		private static void SetTextPrefix(UILabel __instance, ref string value)
		{
			if (Desactivado || !Plugin.EsEspanol || value == null)
			{
				return;
			}
			try
			{
				if (Diccionario.Traducir(value, out var traducido))
				{
					Originales.GetValue(__instance, (UILabel _) =>
					{
						lock (Vivas)
						{
							Vivas.Add(new WeakReference(__instance));
						}
						return new string[1];
					})[0] = value;
					value = traducido;
				}
				else
				{
					if (Originales.TryGetValue(__instance, out var value2))
					{
						value2[0] = null;
					}
					// Los textos que se escriben letra por letra no se piden: solo se traduce la frase completa.
					TypewriterEffect tw = __instance.GetComponent<TypewriterEffect>();
					if (tw == null || !tw.enabled || !tw.isActive)
					{
						Diccionario.PedirAutomatico(value, __instance);
					}
				}
			}
			catch (Exception ex)
			{
				Desactivado = true;
				Plugin.Log.LogError("Traducción instantánea desactivada por un error: " + ex);
			}
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(UILabel), "OnEnable")]
		private static void OnEnablePostfix(UILabel __instance)
		{
			if (Desactivado || !Plugin.EsEspanol)
			{
				return;
			}
			try
			{
				string text = __instance.text;
				if (!string.IsNullOrEmpty(text))
				{
					__instance.text = text;
				}
			}
			catch
			{
			}
		}

		internal static void Reaplicar(bool espanol)
		{
			lock (Vivas)
			{
				Vivas.RemoveAll((WeakReference w) => !(w.Target is UILabel uILabel2) || uILabel2 == null);
				foreach (WeakReference viva in Vivas)
				{
					UILabel uILabel = (UILabel)viva.Target;
					if (Originales.TryGetValue(uILabel, out var value) && value[0] != null)
					{
						uILabel.text = value[0];
					}
				}
			}
		}
	}
}
