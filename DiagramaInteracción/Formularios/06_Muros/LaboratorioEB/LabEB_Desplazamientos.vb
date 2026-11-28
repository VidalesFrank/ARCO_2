Imports System.Data
Imports System.Globalization

Namespace LaboratorioEB

    ''' <summary>Qué trae la tabla de ETABS por piso.</summary>
    Public Enum MagnitudTablaDesplaz
        DerivaEntrepiso      ' Story Drifts → Drift (adimensional); el perfil se integra con las alturas del muro
        Desplazamiento       ' Diaphragm CM Displacements (UX/UY) o Story Max Over Avg (Maximum), en m
    End Enum

    ''' <summary>
    ''' Una tabla de ETABS por piso ya leída: por caso, dirección y piso, el máximo |valor|
    ''' entre pasos (Max/Min) y diafragmas. Solo lectura; no se guarda en el .esm.
    ''' </summary>
    Public Class TablaDesplazLab
        Public Hoja As String
        Public Magnitud As MagnitudTablaDesplaz
        ''' <summary>La hoja tal como se leyó (para guardarla en el proyecto).</summary>
        Public Datos As DataTable
        ''' <summary>True si viene del proyecto (.esm), no de una importación de esta sesión.</summary>
        Public DelProyecto As Boolean
        ''' <summary>Pisos en el orden de ETABS (de arriba hacia abajo).</summary>
        Public ReadOnly PisosOrden As New List(Of String)
        Private ReadOnly _v As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
        Private ReadOnly _casos As New Dictionary(Of String, List(Of String))(StringComparer.OrdinalIgnoreCase)

        Private Shared Function Clave(caso As String, dir As String, piso As String) As String
            Return caso & "|" & dir & "|" & piso
        End Function

        Public Sub Agregar(caso As String, dir As String, piso As String, valor As Double)
            If Double.IsNaN(valor) OrElse Double.IsInfinity(valor) Then Return
            If Not PisosOrden.Contains(piso, StringComparer.OrdinalIgnoreCase) Then PisosOrden.Add(piso)
            If Not _casos.ContainsKey(dir) Then _casos(dir) = New List(Of String)
            If Not _casos(dir).Contains(caso, StringComparer.OrdinalIgnoreCase) Then _casos(dir).Add(caso)
            Dim k = Clave(caso, dir, piso), a = Math.Abs(valor), prev As Double
            If Not _v.TryGetValue(k, prev) OrElse a > prev Then _v(k) = a
        End Sub

        Public Function Casos(dir As String) As List(Of String)
            Dim l As List(Of String) = Nothing
            Return If(_casos.TryGetValue(dir, l), New List(Of String)(l), New List(Of String))
        End Function

        ''' <summary>NaN si el piso no tiene dato en ese caso y dirección.</summary>
        Public Function Valor(caso As String, dir As String, piso As String) As Double
            Dim v As Double
            Return If(piso IsNot Nothing AndAlso _v.TryGetValue(Clave(caso, dir, piso), v), v, Double.NaN)
        End Function

        Public ReadOnly Property Descripcion As String
            Get
                Return If(Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso, "deriva de entrepiso (se integra)", "desplazamiento de piso")
            End Get
        End Property
    End Class

    ''' <summary>
    ''' Desplazamientos por piso desde tablas de ETABS (E17 y E23, columnas por encabezado) y su
    ''' traslado a los niveles de un muro por NOMBRE de piso (SeccionMuro.Piso). El perfil va
    ''' relativo a la base del muro: lo que deforma al muro, no el movimiento del piso de abajo.
    ''' </summary>
    Public NotInheritable Class DesplazamientosLab
        Private Sub New()
        End Sub

        ''' <summary>Hojas que el laboratorio sabe leer (E23 primero).</summary>
        Public Shared ReadOnly HojasCandidatas As String() = {
            "Story Drifts", "Diaphragm Center Of Mass Displacements", "Diaphragm CM Displacements",
            "Story Max Over Avg Displacements", "Story Max Over Avg Displacemnts", "Story Max-Avg Displacements"}

        Private Shared Function Col(dt As DataTable, ParamArray nombres As String()) As Integer
            For Each n In nombres
                For i = 0 To dt.Columns.Count - 1
                    If String.Equals(dt.Columns(i).ColumnName.Trim(), n, StringComparison.OrdinalIgnoreCase) Then Return i
                Next
            Next
            Return -1
        End Function

        Private Shared Function Num(o As Object) As Double
            If o Is Nothing OrElse IsDBNull(o) Then Return Double.NaN
            If TypeOf o Is Double Then Return CDbl(o)
            Dim s = o.ToString().Trim()
            Dim v As Double
            If Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, v) Then Return v
            If Double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, v) Then Return v
            Return Double.NaN
        End Function

        Private Shared Function Txt(o As Object) As String
            Return If(o Is Nothing OrElse IsDBNull(o), "", o.ToString().Trim())
        End Function

        Private Shared Function DirDe(s As String) As String
            s = s.Trim().ToUpperInvariant()
            If s.EndsWith("X") Then Return "X"
            If s.EndsWith("Y") Then Return "Y"
            Return Nothing
        End Function

        ''' <summary>
        ''' Lee una hoja ya cargada (encabezados reales como nombres de columna, como deja
        ''' LeerHojaExcel). Devuelve Nothing si no es una tabla de desplazamientos por piso.
        ''' Se descartan los casos modales.
        ''' </summary>
        Public Shared Function Leer(dt As DataTable, hoja As String) As TablaDesplazLab
            If dt Is Nothing OrElse dt.Rows.Count = 0 Then Return Nothing
            Dim cPiso = Col(dt, "Story")
            Dim cCaso = Col(dt, "Output Case", "OutputCase", "Load Case/Combo", "Load Case", "Load", "Combo")
            If cPiso < 0 OrElse cCaso < 0 Then Return Nothing
            Dim cTipo = Col(dt, "Case Type", "CaseType")
            Dim cPaso = Col(dt, "Step Type", "StepType")
            Dim cDir = Col(dt, "Direction")
            Dim cDrift = Col(dt, "Drift")
            Dim cUx = Col(dt, "UX"), cUy = Col(dt, "UY")
            Dim cMax = Col(dt, "Maximum")

            Dim t As New TablaDesplazLab With {.Hoja = hoja, .Datos = dt}
            If cDrift >= 0 AndAlso cDir >= 0 Then
                t.Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso
            ElseIf (cUx >= 0 AndAlso cUy >= 0) OrElse (cMax >= 0 AndAlso cDir >= 0) Then
                t.Magnitud = MagnitudTablaDesplaz.Desplazamiento
            Else
                Return Nothing
            End If

            For Each r As DataRow In dt.Rows
                Dim piso = Txt(r(cPiso)), caso = Txt(r(cCaso))
                If piso = "" OrElse caso = "" OrElse piso.Equals("Story", StringComparison.OrdinalIgnoreCase) Then Continue For
                If cTipo >= 0 AndAlso Txt(r(cTipo)).IndexOf("Modal", StringComparison.OrdinalIgnoreCase) >= 0 Then Continue For
                If cPaso >= 0 AndAlso Txt(r(cPaso)).Equals("Mode", StringComparison.OrdinalIgnoreCase) Then Continue For
                ' E17 sin "Step Type": el paso viene pegado al nombre ("SX Max").
                If cPaso < 0 AndAlso (caso.EndsWith(" Max", StringComparison.OrdinalIgnoreCase) OrElse caso.EndsWith(" Min", StringComparison.OrdinalIgnoreCase)) Then
                    caso = caso.Substring(0, caso.Length - 4).Trim()
                End If
                If t.Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso Then
                    Dim d = DirDe(Txt(r(cDir)))
                    If d IsNot Nothing Then t.Agregar(caso, d, piso, Num(r(cDrift)))
                ElseIf cUx >= 0 AndAlso cUy >= 0 Then
                    t.Agregar(caso, "X", piso, Num(r(cUx)))
                    t.Agregar(caso, "Y", piso, Num(r(cUy)))
                Else
                    Dim d = DirDe(Txt(r(cDir)))
                    If d IsNot Nothing Then t.Agregar(caso, d, piso, Num(r(cMax)))
                End If
            Next
            Return If(t.PisosOrden.Count = 0, Nothing, t)
        End Function

        ''' <summary>
        ''' u en los niveles del muro (n secciones de abajo hacia arriba → n + 1 niveles: la base de
        ''' cada sección y la cubierta), relativo a la base del muro. NaN donde falta el dato.
        ''' · Deriva: u(k) = u(k−1) + deriva(piso k−1)·h(k−1), con las alturas del propio muro.
        ''' · Desplazamiento: u(k) = U(piso k−1) − U(piso de abajo de la base); si la base es el piso
        '''   más bajo de la tabla, U base = 0.
        ''' </summary>
        Public Shared Function Perfil(t As TablaDesplazLab, caso As String, dir As String,
                                      pisos As IList(Of String), alturas As IList(Of Double),
                                      Optional avisos As List(Of String) = Nothing) As Double()
            Dim n = pisos.Count
            Dim u(n) As Double
            For k = 0 To n : u(k) = Double.NaN : Next
            If t Is Nothing OrElse n = 0 Then Return u
            Dim faltan As New List(Of String)
            u(0) = 0
            If t.Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso Then
                For k = 1 To n
                    Dim d = t.Valor(caso, dir, pisos(k - 1))
                    If Double.IsNaN(d) Then faltan.Add(pisos(k - 1))
                    u(k) = u(k - 1) + d * alturas(k - 1)          ' NaN se propaga hacia arriba: no se inventa
                Next
            Else
                Dim iBase = IndicePiso(t, pisos(0))
                Dim uBase As Double = Double.NaN
                If iBase >= 0 Then
                    uBase = If(iBase + 1 < t.PisosOrden.Count, t.Valor(caso, dir, t.PisosOrden(iBase + 1)), 0.0)
                End If
                If Double.IsNaN(uBase) Then
                    avisos?.Add($"No se identifica el piso bajo la base del muro ({pisos(0)}) en la tabla: perfil sin dato.")
                End If
                For k = 1 To n
                    Dim v = t.Valor(caso, dir, pisos(k - 1))
                    If Double.IsNaN(v) Then faltan.Add(pisos(k - 1))
                    u(k) = v - uBase
                Next
                If Double.IsNaN(uBase) Then u(0) = Double.NaN
            End If
            If faltan.Count > 0 Then avisos?.Add($"Sin dato de {t.Hoja} ({caso}, {dir}) en: {String.Join(", ", faltan)}.")
            Return u
        End Function

        Private Shared Function IndicePiso(t As TablaDesplazLab, piso As String) As Integer
            For i = 0 To t.PisosOrden.Count - 1
                If String.Equals(t.PisosOrden(i), piso, StringComparison.OrdinalIgnoreCase) Then Return i
            Next
            Return -1
        End Function

        ''' <summary>Caso con el mayor desplazamiento en la cubierta del muro (el que gobierna), o Nothing.</summary>
        Public Shared Function CasoPorDefecto(t As TablaDesplazLab, dir As String, pisos As IList(Of String), alturas As IList(Of Double)) As String
            If t Is Nothing Then Return Nothing
            Dim mejor As String = Nothing, uMax = Double.NegativeInfinity
            For Each c In t.Casos(dir)
                Dim u = Perfil(t, c, dir, pisos, alturas)
                Dim top = u(u.Length - 1)
                If Not Double.IsNaN(top) AndAlso top > uMax Then uMax = top : mejor = c
            Next
            Return mejor
        End Function

        ' ── Proyecto ───────────────────────────────────────────────────────
        ' La hoja que se pide es la de DESPLAZAMIENTOS de piso: las derivas se calculan de ella
        ' (Δu / h con las alturas del muro). Story Drifts queda solo como respaldo: es la deriva
        ' máxima del piso y no reconstruye bien el perfil del muro.

        ''' <summary>La tabla que conviene usar: desplazamientos antes que derivas; Max Over Avg antes que diafragma.</summary>
        Public Shared Function Preferida(tablas As IEnumerable(Of TablaDesplazLab)) As TablaDesplazLab
            If tablas Is Nothing Then Return Nothing
            Return tablas.Where(Function(t) t IsNot Nothing AndAlso t.Magnitud = MagnitudTablaDesplaz.Desplazamiento).
                          OrderBy(Function(t) If(t.Hoja.IndexOf("Max", StringComparison.OrdinalIgnoreCase) >= 0, 0, 1)).
                          FirstOrDefault()
        End Function

        ''' <summary>¿El proyecto ya tiene la hoja de desplazamientos de piso?</summary>
        Public Shared Function ProyectoTieneDesplazamientos(proy As Proyecto) As Boolean
            Dim te = proy?.TablasEtabs
            Return te IsNot Nothing AndAlso te.TablaDesplazPiso IsNot Nothing AndAlso te.TablaDesplazPiso.Rows.Count > 0
        End Function

        ''' <summary>Tablas por piso que el proyecto ya trae: desplazamientos (guardados) y Story Drifts (respaldo).</summary>
        Public Shared Function DesdeProyecto(proy As Proyecto) As List(Of TablaDesplazLab)
            Dim l As New List(Of TablaDesplazLab)
            Dim te = proy?.TablasEtabs
            If te Is Nothing Then Return l
            If ProyectoTieneDesplazamientos(proy) Then
                Dim t = Leer(te.TablaDesplazPiso, $"{If(te.HojaDesplazPiso, "Desplazamientos")} (proyecto)")
                If t IsNot Nothing Then t.DelProyecto = True : l.Add(t)
            End If
            Dim sd = Leer(te.TablaStoryDrifts, "Story Drifts (proyecto)")
            If sd IsNot Nothing Then sd.DelProyecto = True : l.Add(sd)
            Return l
        End Function

        ''' <summary>
        ''' Guarda en el proyecto la hoja de desplazamientos (no las derivas). Es un dato de entrada de
        ''' ETABS, como Pier Forces: no toca refuerzo ni resultados. Devuelve False si no es de desplazamientos.
        ''' </summary>
        Public Shared Function GuardarEnProyecto(proy As Proyecto, t As TablaDesplazLab, hojaOriginal As String) As Boolean
            If proy Is Nothing OrElse t Is Nothing OrElse t.Magnitud <> MagnitudTablaDesplaz.Desplazamiento OrElse t.Datos Is Nothing Then Return False
            If proy.TablasEtabs Is Nothing Then proy.TablasEtabs = New cTablasETABS()
            proy.TablasEtabs.TablaDesplazPiso = t.Datos
            proy.TablasEtabs.HojaDesplazPiso = hojaOriginal
            Return True
        End Function

        ''' <summary>
        ''' Lee el Excel y, si trae una hoja de desplazamientos de piso, la guarda en el proyecto.
        ''' Devuelve la hoja guardada (Nothing si el archivo no la trae). Silencioso: lo usa la importación
        ''' de Pier Forces, para que los proyectos nuevos ya queden con ella.
        ''' </summary>
        Public Shared Function CargarEnProyecto(ruta As String, proy As Proyecto) As String
            Dim pref = Preferida(LeerExcel(ruta))
            If pref Is Nothing Then Return Nothing
            Return If(GuardarEnProyecto(proy, pref, pref.Hoja), pref.Hoja, Nothing)
        End Function

        ''' <summary>Lee del Excel todas las hojas reconocibles (ninguna es obligatoria).</summary>
        Public Shared Function LeerExcel(ruta As String) As List(Of TablaDesplazLab)
            Dim l As New List(Of TablaDesplazLab)
            Dim hojas = Funciones_00_Varias.ObtenerHojasExcel(ruta)
            For Each h In hojas.Select(Function(x) x.TrimEnd("$"c)).Distinct(StringComparer.OrdinalIgnoreCase)
                Dim reconocida = HojasCandidatas.Any(Function(c) h.Equals(c, StringComparison.OrdinalIgnoreCase)) OrElse
                                 h.IndexOf("Drift", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                 (h.IndexOf("Displacement", StringComparison.OrdinalIgnoreCase) >= 0 AndAlso h.IndexOf("Joint", StringComparison.OrdinalIgnoreCase) < 0)
                If Not reconocida Then Continue For
                Dim t = Leer(Funciones_00_Varias.LeerHojaExcel(ruta, h), h)
                If t IsNot Nothing Then l.Add(t)
            Next
            Return l
        End Function
    End Class

End Namespace
