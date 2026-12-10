Imports ARCO.eNumeradores

' ═══════════════════════════════════════════════════════════════════════════════
'  Informe de Estado del Proyecto (muros) — DATOS y REDACCIÓN, sin UI.
'
'  Antes el informe era la plantilla FormatosRevisión\Prueba_Reporte.docx con
'  marcadores ({Densidad_X}, {Grafico_Derivas}…) y la redacción la escribía el
'  ingeniero a mano. Ahora la plantilla es conocimiento de ARCO: la estructura,
'  los criterios y los textos viven aquí y en docs/informe-estado-muros.md.
'
'  · InformeEstadoMurosDatos.Recopilar(proyecto) → DatosInformeEstado: todo lo
'    que el informe necesita, leído de las fuentes ya unificadas del módulo
'    (MurosFichaService, MurosAlturaService, DesplazamientosLab, MurosMacroService).
'  · InformeEstadoMurosRedaccion.*: un texto y un veredicto por sección.
'
'  Regla: el texto dice SOLO lo que los datos sostienen. Si falta un dato, lo
'  dice ("sin área en planta", "no hay derivas cargadas"); nunca rellena.
' ═══════════════════════════════════════════════════════════════════════════════

''' <summary>Veredicto de una fila de verificación del informe.</summary>
Public Enum VerificacionInforme
    Cumple
    NoCumple
    ''' <summary>Hay dato pero la empresa no fijó un criterio (p. ej. densidad).</summary>
    Informativo
    SinDato
End Enum

''' <summary>Un texto redactado por ARCO y su veredicto.</summary>
Public Class SeccionRedactada
    Public Property Resultado As String = ""       ' valor corto para la columna "Resultado"
    Public Property Verificacion As VerificacionInforme = VerificacionInforme.SinDato
    Public Property Texto As String = ""           ' párrafo de observación
End Class

''' <summary>Deriva de un piso, en fracción (0.01 = 1 %).</summary>
Public Class DerivaInforme
    Public Property Piso As String
    Public Property Z As Double
    Public Property Deriva As Double
End Class

''' <summary>Espesores de un grupo de muros (dirección × tipo) en altura.</summary>
Public Class EspesoresGrupo
    Public Property Direccion As eDireccion
    Public Property Protagonicos As Boolean
    Public Property NMuros As Integer
    ''' <summary>Espesor más frecuente en la base del grupo (m). NaN si no hay.</summary>
    Public Property TwBase As Double = Double.NaN
    ''' <summary>Reducciones: espesor menor que el de la base → primer piso (más bajo) donde aparece.</summary>
    Public Property Reducciones As New List(Of KeyValuePair(Of Double, String))
End Class

Public Class MuroALRInforme
    Public Property Label As String
    Public Property Direccion As eDireccion
    Public Property Protagonico As Boolean
    Public Property ALR_G As Double
    Public Property ALR_D As Double
End Class

''' <summary>Un tramo de muro en altura (para el alzado de espesores).</summary>
Public Class TramoMuroInforme
    Public Property Piso As String
    Public Property ZBot As Double
    Public Property ZTop As Double
    ''' <summary>Espesor de planos (m, redondeado a 1 cm).</summary>
    Public Property Tw As Double
End Class

''' <summary>Lo que las figuras necesitan de cada muro: planta, %Vb, espesores en altura.</summary>
Public Class MuroInforme
    Public Property Label As String
    Public Property Direccion As eDireccion
    Public Property Protagonico As Boolean
    ''' <summary>Fracción del cortante sísmico de su dirección.</summary>
    Public Property PorcV As Double
    ''' <summary>+1 = el ingeniero lo incluyó como protagónico; −1 = lo sacó; 0 = regla automática.</summary>
    Public Property AjusteManual As Integer
    Public Property TwBase As Double = Double.NaN
    ''' <summary>Rectángulo en planta (m). Vacío si el muro no tiene longitud.</summary>
    Public Property Planta As System.Drawing.RectangleF
    Public Property Tramos As New List(Of TramoMuroInforme)
End Class

''' <summary>Espesor de un muro: el de su base y cuántos pisos tiene con cada espesor.</summary>
Public Class EspesorMuroInforme
    Public Property Label As String
    Public Property Direccion As eDireccion
    Public Property Protagonico As Boolean
    Public Property TwBase As Double = Double.NaN
    ''' <summary>Espesor (m, redondeado a 1 cm) → número de pisos.</summary>
    Public Property PisosPorTw As New Dictionary(Of Double, Integer)
End Class

Public Class DatosInformeEstado
    Public Property NMuros As Integer
    Public Property NPisos As Integer
    Public Property AlturaMax As Double = Double.NaN
    Public Property AreaPlanta As Double
    Public Property DensidadX As Double             ' fracción
    Public Property DensidadY As Double
    Public Property IMX As Double                   ' fracción por piso
    Public Property IMY As Double
    Public Property NProtX As Integer
    Public Property NProtY As Integer
    Public Property NMurosX As Integer
    Public Property NMurosY As Integer
    Public Property PctVProtX As Double             ' fracción del cortante sísmico
    Public Property PctVProtY As Double
    ''' <summary>Criterio con que se eligieron los protagónicos (por proyecto).</summary>
    Public Property Criterio As New MurosMacroService.CriterioProtagonicos()
    ''' <summary>Límites de ALR del proyecto (Parámetros de diseño → Condiciones del proyecto).</summary>
    Public Property LimALR As New MurosFichaService.LimitesALR()
    ''' <summary>Δmáx/Δprom por piso, de abajo hacia arriba (MurosTorsionService). Vacío = sin dato.</summary>
    Public Property TorsionX As New List(Of TorsionPiso)
    Public Property TorsionY As New List(Of TorsionPiso)
    Public Property FactorForma As Double
    ''' <summary>Rectángulos de los muros en planta (m): la huella con la que se mide BL/BT.</summary>
    Public Property Huella As New List(Of System.Drawing.RectangleF)
    ''' <summary>Dimensiones de la envolvente de la huella en X y en Y (m).</summary>
    Public Property LargoX As Double
    Public Property LargoY As Double

    ''' <summary>Derivas sin fisurar (envolvente por piso), ordenadas de abajo hacia arriba.</summary>
    Public Property DerivasX As New List(Of DerivaInforme)
    Public Property DerivasY As New List(Of DerivaInforme)
    ''' <summary>De dónde salieron las derivas: "desplazamientos", "Story Drifts" o "".</summary>
    Public Property FuenteDerivas As String = ""
    ''' <summary>Derivas del modelo fisurado (E·Icr), sin el factor 0.7.</summary>
    Public Property DerivasCrX As New List(Of DerivaInforme)
    Public Property DerivasCrY As New List(Of DerivaInforme)

    Public Property ALR As New List(Of MuroALRInforme)
    Public Property Espesores As New List(Of EspesoresGrupo)
    Public Property EspesorPorMuro As New List(Of EspesorMuroInforme)
    Public Property Muros As New List(Of MuroInforme)
    ''' <summary>Pisos con muros, de abajo hacia arriba (nombre y cotas).</summary>
    Public Property Pisos As New List(Of MurosAlturaService.PisoAltura)
End Class

' ═══════════════════════════════════════════════════════════════════════════════
'  DATOS
' ═══════════════════════════════════════════════════════════════════════════════
Public NotInheritable Class InformeEstadoMurosDatos

    Public Shared Function Recopilar(proyecto As Proyecto) As DatosInformeEstado
        Dim d As New DatosInformeEstado
        Dim cm = proyecto?.Elementos?.Muros
        If cm Is Nothing OrElse cm.Lista_Muros Is Nothing Then Return d
        Dim muros = cm.Lista_Muros.Where(Function(m) m IsNot Nothing).ToList()

        d.NMuros = muros.Count
        d.NPisos = MurosMacroService.NumeroPisos(muros)
        Dim alturas = muros.Select(Function(m) MurosFichaService.AlturaMuro(m)).Where(Function(h) Not Double.IsNaN(h)).ToList()
        If alturas.Count > 0 Then d.AlturaMax = alturas.Max()
        d.AreaPlanta = If(proyecto.Info IsNot Nothing, proyecto.Info.Area, 0)
        ' Con el área ACTUAL: la guardada al pulsar Calcular queda en 0 si el área se escribió después.
        MurosMacroService.ActualizarDensidades(cm, d.AreaPlanta)
        d.DensidadX = cm.Densidad_X : d.DensidadY = cm.Densidad_Y
        d.IMX = cm.IM_X : d.IMY = cm.IM_Y
        ' Con la regla y los ajustes actuales: un .esm anterior trae la clasificación de la regla vieja.
        ' Sin %Vb calculado no hay con qué clasificar y se respeta lo que tenga cada muro.
        If muros.Any(Function(m) m.Porc_Vs > 0) Then MurosMacroService.ActualizarProtagonicos(cm)
        d.Criterio = MurosMacroService.CriterioProtagonicos.De(cm)
        d.LimALR = MurosFichaService.LimitesALR.De(cm)
        CargarHuella(muros, d)
        MarcarAjustes(cm, d, muros)

        Dim mx = muros.Where(Function(m) m.Direccion = eDireccion.X).ToList()
        Dim my = muros.Where(Function(m) m.Direccion = eDireccion.Y).ToList()
        d.NMurosX = mx.Count : d.NMurosY = my.Count
        d.NProtX = mx.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Count()
        d.NProtY = my.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Count()
        d.PctVProtX = mx.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Sum(Function(m) CDbl(m.Porc_Vs))
        d.PctVProtY = my.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Sum(Function(m) CDbl(m.Porc_Vs))

        For Each m In muros
            If m.ALR_D <= 0 AndAlso m.ALR_G <= 0 Then Continue For
            d.ALR.Add(New MuroALRInforme With {
                .Label = If(String.IsNullOrWhiteSpace(m.Label), m.Name, m.Label),
                .Direccion = m.Direccion,
                .Protagonico = (m.TipoMuro = eTipoMuro.Protagonico),
                .ALR_G = m.ALR_G, .ALR_D = m.ALR_D})
        Next

        For Each m In muros
            Dim e As New EspesorMuroInforme With {
                .Label = If(String.IsNullOrWhiteSpace(m.Label), m.Name, m.Label),
                .Direccion = m.Direccion, .Protagonico = (m.TipoMuro = eTipoMuro.Protagonico)}
            Dim b = MurosFichaService.SeccionBase(m)
            If b IsNot Nothing AndAlso b.tw_Planos > 0 Then e.TwBase = Math.Round(CDbl(b.tw_Planos), 2)
            For Each sec In If(m.Lista_Secciones, New List(Of SeccionMuro)())
                If sec Is Nothing OrElse sec.tw_Planos <= 0 Then Continue For
                Dim tw = Math.Round(CDbl(sec.tw_Planos), 2)
                e.PisosPorTw(tw) = If(e.PisosPorTw.ContainsKey(tw), e.PisosPorTw(tw), 0) + 1
            Next
            d.EspesorPorMuro.Add(e)
        Next

        Dim pisos = MurosAlturaService.Pisos(muros)
        For Each dirr In {eDireccion.X, eDireccion.Y}
            For Each prot In {True, False}
                Dim grupo = muros.Where(Function(m) m.Direccion = dirr AndAlso (m.TipoMuro = eTipoMuro.Protagonico) = prot).ToList()
                If grupo.Count > 0 Then d.Espesores.Add(EspesoresDe(grupo, dirr, prot, pisos))
            Next
        Next

        d.Pisos = pisos.OrderBy(Function(x) x.ZBot).ToList()
        CargarDerivas(proyecto, pisos, d)
        Try
            Dim tabla = proyecto.TablasEtabs?.TablaDesplazPiso
            d.TorsionX = MurosTorsionService.PorPiso(tabla, "X", pisos)
            d.TorsionY = MurosTorsionService.PorPiso(tabla, "Y", pisos)
        Catch ex As Exception
            Logger.Error(ex, "InformeEstadoMurosDatos.Torsion")
        End Try
        Return d
    End Function

    ''' <summary>Marca en d.Muros (mismo orden que muros) los que el ingeniero cambió respecto a la regla.</summary>
    Private Shared Sub MarcarAjustes(cm As cMuros, d As DatosInformeEstado, muros As List(Of Muro))
        For Each dirr In {eDireccion.X, eDireccion.Y}
            Dim orden = MurosMacroService.OrdenadosPorVb(muros, dirr)
            Dim nAuto = MurosMacroService.NumeroProtagonicos(orden.Select(Function(m) CDbl(m.Porc_Vs)).ToList(), d.Criterio)
            For i = 0 To orden.Count - 1
                Dim prot = orden(i).TipoMuro = eTipoMuro.Protagonico
                If prot = (i < nAuto) Then Continue For
                If cm.Prot_Incluidos.Contains(orden(i).Name) OrElse cm.Prot_Excluidos.Contains(orden(i).Name) Then
                    d.Muros(muros.IndexOf(orden(i))).AjusteManual = If(prot, 1, -1)
                End If
            Next
        Next
    End Sub

    ''' <summary>
    ''' Espesor de base (el más frecuente entre las secciones de base) y, para cada espesor menor,
    ''' el piso más bajo donde algún muro del grupo lo tiene. Espesores redondeados a 1 cm para no
    ''' separar 0.15 de 0.1500001.
    ''' </summary>
    Public Shared Function EspesoresDe(grupo As List(Of Muro), dirr As eDireccion, prot As Boolean,
                                pisos As IList(Of MurosAlturaService.PisoAltura)) As EspesoresGrupo
        Dim g As New EspesoresGrupo With {.Direccion = dirr, .Protagonicos = prot, .NMuros = grupo.Count}
        Dim bases = grupo.Select(Function(m) MurosFichaService.SeccionBase(m)).
                          Where(Function(s) s IsNot Nothing AndAlso s.tw_Planos > 0).
                          Select(Function(s) Math.Round(CDbl(s.tw_Planos), 2)).ToList()
        If bases.Count = 0 Then Return g
        g.TwBase = bases.GroupBy(Function(t) t).OrderByDescending(Function(x) x.Count()).ThenByDescending(Function(x) x.Key).First().Key

        Dim primerPiso As New Dictionary(Of Double, Tuple(Of Double, String))
        For Each m In grupo
            If m.Lista_Secciones Is Nothing Then Continue For
            For Each s In m.Lista_Secciones
                If s Is Nothing OrElse s.tw_Planos <= 0 Then Continue For
                Dim tw = Math.Round(CDbl(s.tw_Planos), 2)
                If tw >= g.TwBase Then Continue For
                Dim previo As Tuple(Of Double, String) = Nothing
                If Not primerPiso.TryGetValue(tw, previo) OrElse s.Coor_Z_Bot < previo.Item1 Then
                    primerPiso(tw) = Tuple.Create(CDbl(s.Coor_Z_Bot), s.Piso)
                End If
            Next
        Next
        For Each kv In primerPiso.OrderByDescending(Function(x) x.Key)
            g.Reducciones.Add(New KeyValuePair(Of Double, String)(kv.Key, kv.Value.Item2))
        Next
        Return g
    End Function

    ''' <summary>
    ''' Huella en planta (un rectángulo por muro, Lw en su dirección) y BL/BT de su envolvente.
    ''' Se calcula aquí, no se lee Factor_Forma guardado: CalcularGeometriaMuros incluía el origen
    ''' de ETABS en la envolvente hasta 2026-12-03.
    ''' </summary>
    Private Shared Sub CargarHuella(muros As List(Of Muro), d As DatosInformeEstado)
        For Each m In muros
            Dim b = MurosFichaService.SeccionBase(m)
            Dim lw As Double = If(m.Lw > 0, m.Lw, If(b IsNot Nothing, CDbl(b.Lw_Model), 0))
            Dim tw As Double = If(m.tw > 0, m.tw, If(b IsNot Nothing, CDbl(b.tw_Model), 0))
            Dim mi As New MuroInforme With {
                .Label = If(String.IsNullOrWhiteSpace(m.Label), m.Name, m.Label), .Direccion = m.Direccion,
                .Protagonico = (m.TipoMuro = eTipoMuro.Protagonico), .PorcV = m.Porc_Vs}
            If b IsNot Nothing AndAlso b.tw_Planos > 0 Then mi.TwBase = Math.Round(CDbl(b.tw_Planos), 2)
            For Each sec In If(m.Lista_Secciones, New List(Of SeccionMuro)())
                If sec Is Nothing OrElse sec.tw_Planos <= 0 Then Continue For
                mi.Tramos.Add(New TramoMuroInforme With {.Piso = sec.Piso, .ZBot = sec.Coor_Z_Bot, .ZTop = sec.Coor_Z_Top,
                                                         .Tw = Math.Round(CDbl(sec.tw_Planos), 2)})
            Next
            d.Muros.Add(mi)
            If lw <= 0 Then Continue For
            If m.Direccion = eDireccion.Y Then
                mi.Planta = New System.Drawing.RectangleF(CSng(m.Coor_X - tw / 2), CSng(m.Coor_Y - lw / 2), CSng(tw), CSng(lw))
            Else
                mi.Planta = New System.Drawing.RectangleF(CSng(m.Coor_X - lw / 2), CSng(m.Coor_Y - tw / 2), CSng(lw), CSng(tw))
            End If
            d.Huella.Add(mi.Planta)
        Next
        If d.Huella.Count = 0 Then Return
        d.LargoX = d.Huella.Max(Function(r) CDbl(r.Right)) - d.Huella.Min(Function(r) CDbl(r.Left))
        d.LargoY = d.Huella.Max(Function(r) CDbl(r.Bottom)) - d.Huella.Min(Function(r) CDbl(r.Top))
        If d.LargoX > 0 AndAlso d.LargoY > 0 Then d.FactorForma = Math.Max(d.LargoX, d.LargoY) / Math.Min(d.LargoX, d.LargoY)
    End Sub

    Private Shared Sub CargarDerivas(proyecto As Proyecto, pisos As IList(Of MurosAlturaService.PisoAltura), d As DatosInformeEstado)
        ' 1) Envolvente desde la tabla de desplazamientos guardada (la misma del dashboard).
        Try
            Dim tablas = LaboratorioEB.DesplazamientosLab.DesdeProyecto(proyecto)
            Dim t = If(LaboratorioEB.DesplazamientosLab.Preferida(tablas), tablas.FirstOrDefault())
            If t IsNot Nothing Then
                d.DerivasX = Convertir(MurosAlturaService.Derivas(t, "X", pisos))
                d.DerivasY = Convertir(MurosAlturaService.Derivas(t, "Y", pisos))
                If d.DerivasX.Count > 0 OrElse d.DerivasY.Count > 0 Then
                    d.FuenteDerivas = If(t.Magnitud = LaboratorioEB.MagnitudTablaDesplaz.Desplazamiento, "desplazamientos de piso", "Story Drifts")
                End If
            End If
        Catch ex As Exception
            Logger.Error(ex, "InformeEstadoMurosDatos.CargarDerivas")
        End Try

        ' 2) Respaldo: menú Derivas (Story Drifts importado en la página principal).
        Dim rg = proyecto.ResultadosGlobales
        If rg IsNot Nothing AndAlso d.DerivasX.Count = 0 AndAlso d.DerivasY.Count = 0 Then
            d.DerivasX = Convertir(rg.DerivasX)
            d.DerivasY = Convertir(rg.DerivasY)
            If d.DerivasX.Count > 0 OrElse d.DerivasY.Count > 0 Then d.FuenteDerivas = "Story Drifts (menú Derivas)"
        End If
        If rg IsNot Nothing Then
            d.DerivasCrX = Convertir(rg.DerivaCrX)
            d.DerivasCrY = Convertir(rg.DerivaCrY)
        End If
    End Sub

    Private Shared Function Convertir(l As IEnumerable(Of MurosAlturaService.DerivaPiso)) As List(Of DerivaInforme)
        If l Is Nothing Then Return New List(Of DerivaInforme)
        Return l.Select(Function(x) New DerivaInforme With {.Piso = x.Piso, .Z = x.ZTop, .Deriva = x.Deriva}).
                 OrderBy(Function(x) x.Z).ToList()
    End Function

    Private Shared Function Convertir(l As IEnumerable(Of cDeriva)) As List(Of DerivaInforme)
        If l Is Nothing Then Return New List(Of DerivaInforme)
        Return l.Where(Function(x) x IsNot Nothing AndAlso x.Piso IsNot Nothing).
                 Select(Function(x) New DerivaInforme With {.Piso = x.Piso.Nombre, .Z = x.Piso.CoorZ, .Deriva = x.Deriva}).
                 OrderBy(Function(x) x.Z).ToList()
    End Function

End Class

' ═══════════════════════════════════════════════════════════════════════════════
'  REDACCIÓN
' ═══════════════════════════════════════════════════════════════════════════════
Public NotInheritable Class InformeEstadoMurosRedaccion

    ''' <summary>Límite de deriva para concreto, NSR-10 A.6.4.1 (el mismo del dashboard).</summary>
    Public Shared ReadOnly Property DerivaLimite As Double
        Get
            Return MurosAlturaService.DERIVA_LIMITE
        End Get
    End Property

    ''' <summary>Factor de ajuste de las derivas con secciones fisuradas (NSR-10 A.6.4.1.2).</summary>
    Public Const FACTOR_FISURADO As Double = 0.7

    ''' <summary>Factor de forma a partir del cual la planta se describe como alargada (criterio previo de ARCO).</summary>
    Public Const FACTOR_FORMA_ALARGADA As Double = 2.0

    ''' <summary>BL/BT desde el que se resalta una advertencia en el reporte (ingeniero, 2026-12-10).</summary>
    Public Const FACTOR_FORMA_ADVERTENCIA As Double = 3.5
    ''' <summary>Comienzo de línea que el .docx pone en negrita y rojo (InformeEstadoMurosService).</summary>
    Public Const PREFIJO_ADVERTENCIA As String = "ADVERTENCIA:"

    Private Shared ReadOnly CulturaCO As Globalization.CultureInfo = Globalization.CultureInfo.GetCultureInfo("es-CO")

    ''' <summary>Número con coma decimal (como en los informes de la empresa).</summary>
    Public Shared Function N(v As Double, Optional dec As Integer = 2) As String
        Return v.ToString("F" & dec, CulturaCO)
    End Function

    Public Shared Function Pct(fraccion As Double, Optional dec As Integer = 2) As String
        Return N(fraccion * 100, dec) & " %"
    End Function

    ''' <summary>Porcentaje sin decimales si es entero: 35 %, 32,5 %.</summary>
    Public Shared Function PctCorto(fraccion As Double) As String
        Dim v = Math.Round(fraccion * 100, 1)
        Return N(v, If(v = Math.Round(v), 0, 1)) & " %"
    End Function

    Public Shared Function TextoVerificacion(v As VerificacionInforme) As String
        Select Case v
            Case VerificacionInforme.Cumple : Return "✓ Cumple"
            Case VerificacionInforme.NoCumple : Return "✗ No cumple"
            Case VerificacionInforme.Informativo : Return "Informativo"
            Case Else : Return "Sin dato"
        End Select
    End Function

    ' ── Densidad ─────────────────────────────────────────────────────────────
    ''' <summary>
    ''' Densidad = ΣAg / área en planta, IM = densidad / pisos. La empresa no tiene un umbral
    ''' fijado: la fila es informativa (no se inventa un ✓).
    ''' </summary>
    Public Shared Function Densidad(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        If d.NMuros = 0 Then
            s.Texto = "No hay muros calculados en el proyecto."
            Return s
        End If
        If d.AreaPlanta <= 0 Then
            s.Resultado = "Sin área en planta"
            s.Texto = "No se definió el área en planta típica en Información General; sin ella no es posible calcular la densidad de muros."
            Return s
        End If
        s.Verificacion = VerificacionInforme.Informativo
        If d.NPisos > 0 Then
            s.Resultado = $"X = {Pct(d.DensidadX)} (IM = {Pct(d.IMX, 3)}) · Y = {Pct(d.DensidadY)} (IM = {Pct(d.IMY, 3)})"
        Else
            s.Resultado = $"X = {Pct(d.DensidadX)} · Y = {Pct(d.DensidadY)}"
        End If
        Dim txt = $"El proyecto presenta una densidad de muros (área de muros sobre área en planta típica de {N(d.AreaPlanta, 1)} m²) " &
                  $"de {Pct(d.DensidadX)} en la dirección X y {Pct(d.DensidadY)} en la dirección Y"
        If d.NPisos > 0 Then
            txt &= $"; por número de pisos ({d.NPisos}), el índice de muros es {Pct(d.IMX, 3)} en X y {Pct(d.IMY, 3)} en Y"
        End If
        txt &= "."
        Dim mayor = Math.Max(d.DensidadX, d.DensidadY), menor = Math.Min(d.DensidadX, d.DensidadY)
        If menor > 0 AndAlso mayor / menor >= 1.5 Then
            txt &= $" La dirección {If(d.DensidadX < d.DensidadY, "X", "Y")} tiene una densidad notablemente menor " &
                   $"({N(mayor / menor, 1)} veces menos), por lo que es la que gobierna el control de desplazamientos."
        End If
        s.Texto = txt
        Return s
    End Function

    ' ── Derivas ──────────────────────────────────────────────────────────────
    Public Shared Function MaxDeriva(l As IList(Of DerivaInforme)) As DerivaInforme
        If l Is Nothing OrElse l.Count = 0 Then Return Nothing
        Return l.OrderByDescending(Function(x) x.Deriva).First()
    End Function

    ''' <summary>Cuánto puede crecer la deriva del último nivel respecto al inferior antes de avisar.</summary>
    Public Const SALTO_ULTIMO_NIVEL As Double = 1.3

    ''' <summary>
    ''' (último nivel, nivel inferior) si la deriva máxima está en el nivel más alto y supera
    ''' SALTO_ULTIMO_NIVEL veces la del nivel inferior; Nothing en otro caso. Un salto así suele ser un
    ''' apéndice o una cubierta con poca altura, no el comportamiento del sistema de muros.
    ''' </summary>
    Public Shared Function SaltoEnUltimoNivel(l As IList(Of DerivaInforme)) As Tuple(Of DerivaInforme, DerivaInforme)
        If l Is Nothing OrElse l.Count < 3 Then Return Nothing
        Dim orden = l.OrderBy(Function(x) x.Z).ToList()
        Dim ultimo = orden.Last(), anterior = orden(orden.Count - 2)
        If anterior.Deriva <= 0 OrElse ultimo.Deriva < orden.Max(Function(x) x.Deriva) Then Return Nothing
        If ultimo.Deriva > SALTO_ULTIMO_NIVEL * anterior.Deriva Then Return Tuple.Create(ultimo, anterior)
        Return Nothing
    End Function

    Public Shared Function Derivas(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        Dim mx = MaxDeriva(d.DerivasX), my = MaxDeriva(d.DerivasY)
        If mx Is Nothing AndAlso my Is Nothing Then
            s.Texto = "No hay derivas cargadas en el proyecto. Importe la tabla de desplazamientos de piso de ETABS " &
                      "(con Pier Forces o desde el laboratorio de elementos de borde) o el Story Drifts desde el menú Derivas."
            Return s
        End If

        Dim lim = DerivaLimite
        Dim partes As New List(Of String)
        If mx IsNot Nothing Then partes.Add($"{Pct(mx.Deriva)} en X (piso {mx.Piso})")
        If my IsNot Nothing Then partes.Add($"{Pct(my.Deriva)} en Y (piso {my.Piso})")
        Dim cortos As New List(Of String)
        If mx IsNot Nothing Then cortos.Add($"X {Pct(mx.Deriva)}")
        If my IsNot Nothing Then cortos.Add($"Y {Pct(my.Deriva)}")
        s.Resultado = "Máx.: " & String.Join(" · ", cortos)

        Dim cumpleSF = (mx Is Nothing OrElse mx.Deriva <= lim) AndAlso (my Is Nothing OrElse my.Deriva <= lim)
        Dim txt = $"Con secciones sin fisurar (E·Ig), la deriva máxima es {String.Join(" y ", partes)}, " &
                  If(cumpleSF, $"inferior al límite de {Pct(lim, 1)} del numeral A.6.4.1 de la NSR-10",
                               $"superior al límite de {Pct(lim, 1)} del numeral A.6.4.1 de la NSR-10") & "."
        If mx Is Nothing OrElse my Is Nothing Then
            txt &= $" No hay derivas para la dirección {If(mx Is Nothing, "X", "Y")}: esa dirección queda sin verificar."
        End If
        For Each par In {Tuple.Create("X", d.DerivasX), Tuple.Create("Y", d.DerivasY)}
            Dim salto = SaltoEnUltimoNivel(par.Item2)
            If salto IsNot Nothing Then
                txt &= $" En {par.Item1} la máxima está en el último nivel ({salto.Item1.Piso}) y es {N(salto.Item1.Deriva / salto.Item2.Deriva, 1)} " &
                       $"veces la del nivel inferior ({Pct(salto.Item2.Deriva)} en {salto.Item2.Piso}): conviene revisar ese nivel en el modelo " &
                       "(altura de entrepiso, cubierta o apéndice) antes de concluir."
            End If
        Next

        Dim cx = MaxDeriva(d.DerivasCrX), cy = MaxDeriva(d.DerivasCrY)
        Dim cumpleCr As Boolean = True
        If cx IsNot Nothing OrElse cy IsNot Nothing Then
            Dim vx = If(cx Is Nothing, 0, cx.Deriva * FACTOR_FISURADO)
            Dim vy = If(cy Is Nothing, 0, cy.Deriva * FACTOR_FISURADO)
            cumpleCr = vx <= lim AndAlso vy <= lim
            txt &= $" Con los muros fisurados (E·Icr) y el factor de ajuste de {N(FACTOR_FISURADO, 1)} del mismo numeral, " &
                   $"la deriva máxima es {Pct(vx)} en X y {Pct(vy)} en Y, " &
                   If(cumpleCr, "también dentro del límite.", "por encima del límite.")
            If cumpleSF AndAlso Not cumpleCr Then
                txt &= " Aunque las derivas sin fisurar cumplen, se recomienda rigidizar la estructura: con secciones fisuradas " &
                       "no permanecería elástica cuando se demande."
            End If
        Else
            txt &= " No se cargaron derivas del modelo fisurado; la verificación se limita a secciones sin fisurar."
        End If

        If Not String.IsNullOrEmpty(d.FuenteDerivas) Then txt &= $" Fuente: {d.FuenteDerivas} (valores de ETABS sin amplificar)."
        s.Texto = txt
        Dim completo = mx IsNot Nothing AndAlso my IsNot Nothing
        s.Verificacion = If(Not (cumpleSF AndAlso cumpleCr), VerificacionInforme.NoCumple,
                            If(completo, VerificacionInforme.Cumple, VerificacionInforme.SinDato))
        Return s
    End Function

    ' ── ALR ──────────────────────────────────────────────────────────────────
    Public Shared Function ALR(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        If d.ALR.Count = 0 Then
            s.Texto = "No hay relaciones de carga axial calculadas (ejecute el cálculo de macroparámetros de muros)."
            Return s
        End If
        Dim lim = d.LimALR.Limite, moderado = d.LimALR.Moderado, alerta = d.LimALR.Alerta
        Dim prot = d.ALR.Where(Function(a) a.Protagonico).ToList()
        Dim comp = d.ALR.Where(Function(a) Not a.Protagonico).ToList()
        Dim maxProt = If(prot.Count > 0, prot.Max(Function(a) a.ALR_D), Double.NaN)
        Dim sobre = d.ALR.Where(Function(a) a.ALR_D > lim).OrderByDescending(Function(a) a.ALR_D).ToList()

        s.Resultado = If(Double.IsNaN(maxProt), $"Máx.: {Pct(d.ALR.Max(Function(a) a.ALR_D), 1)}", $"Máx. protagónicos: {Pct(maxProt, 1)}")
        Dim txt = "Para cargas últimas de diseño (N: cargas gravitacionales más el incremento por efectos sísmicos), "
        If prot.Count > 0 Then
            txt &= $"la relación de carga axial máxima de los muros protagónicos es {Pct(maxProt, 1)} de f'c·Ag " &
                   $"({Pct(prot.Max(Function(a) a.ALR_G), 1)} en condición gravitacional)"
            If maxProt <= moderado Then
                txt &= $", por debajo del nivel moderado de {PctCorto(moderado)}."
            ElseIf maxProt <= lim Then
                txt &= $", entre el nivel moderado ({PctCorto(moderado)}) y el límite de {PctCorto(lim)}."
            Else
                txt &= $", por encima del límite de {PctCorto(lim)}."
            End If
        Else
            txt &= $"la relación de carga axial máxima es {Pct(d.ALR.Max(Function(a) a.ALR_D), 1)} de f'c·Ag (no hay muros protagónicos clasificados)."
        End If

        Dim enAviso = prot.Where(Function(a) a.ALR_D > alerta AndAlso a.ALR_D <= lim).OrderByDescending(Function(a) a.ALR_D).ToList()
        If enAviso.Count > 0 Then
            txt &= $" Los protagónicos {ListaLabels(enAviso)} pasan del nivel de aviso de {PctCorto(alerta)}: conviene " &
                   "controlar su carga axial o su espesor antes de avanzar en el diseño."
        End If

        Dim sobreComp = sobre.Where(Function(a) Not a.Protagonico).ToList()
        Dim sobreProt = sobre.Where(Function(a) a.Protagonico).ToList()
        If sobreProt.Count > 0 Then
            txt &= $" Superan el {PctCorto(lim)} los muros protagónicos {ListaLabels(sobreProt)}: deben revisarse, porque controlan los desplazamientos."
        End If
        If sobreComp.Count > 0 Then
            txt &= $" Entre los muros no protagónicos, {sobreComp.Count} {If(sobreComp.Count = 1, "supera", "superan")} el {PctCorto(lim)} " &
                   $"({ListaLabels(sobreComp)}); no desempeñan un papel significativo frente a los desplazamientos horizontales, " &
                   "pero en la revisión se verificará que su detallado de confinamiento sea acorde con esa demanda."
        End If
        If sobre.Count = 0 Then txt &= $" Ningún muro supera el {PctCorto(lim)}."
        s.Texto = txt
        s.Verificacion = If(sobreProt.Count > 0, VerificacionInforme.NoCumple, VerificacionInforme.Cumple)
        Return s
    End Function

    Private Shared Function ListaLabels(l As IEnumerable(Of MuroALRInforme), Optional maximo As Integer = 8) As String
        Dim xs = l.Select(Function(a) $"{a.Label} ({Pct(a.ALR_D, 0)})").ToList()
        If xs.Count <= maximo Then Return String.Join(", ", xs)
        Return String.Join(", ", xs.Take(maximo)) & $" y {xs.Count - maximo} más"
    End Function

    ' ── Muros protagónicos ───────────────────────────────────────────────────
    Public Shared Function Protagonicos(d As DatosInformeEstado) As String
        If d.NProtX + d.NProtY = 0 Then
            Return "No hay muros protagónicos clasificados; recalcule los macroparámetros del módulo de muros."
        End If
        Dim cr = d.Criterio
        Dim txt = "Se definieron los muros representativos (protagónicos) en cada dirección principal según su participación " &
                  "en el cortante sísmico. Se calculó el porcentaje de cortante basal (%Vb) de cada muro y se ordenaron de mayor a menor: " &
                  $"se agregan muros hasta acumular al menos el {PctCorto(cr.Minimo)} del cortante de la dirección; desde ahí se siguen agregando " &
                  $"hasta el primer cambio de pendiente del %Vb acumulado (un muro que toma el {PctCorto(cr.Salto)} o menos de lo que toma el anterior) " &
                  $"y, en todo caso, solo hasta alcanzar el {PctCorto(cr.Maximo)}."
        Dim mas = d.Muros.Where(Function(m) m.AjusteManual > 0).Select(Function(m) m.Label).ToList()
        Dim menos = d.Muros.Where(Function(m) m.AjusteManual < 0).Select(Function(m) m.Label).ToList()
        If mas.Count + menos.Count > 0 Then
            Dim partes As New List(Of String)
            If mas.Count > 0 Then partes.Add($"se {If(mas.Count = 1, "incluyó", "incluyeron")} {UnirConY(mas)}")
            If menos.Count > 0 Then partes.Add($"se {If(menos.Count = 1, "retiró", "retiraron")} {UnirConY(menos)}")
            txt &= $" Por criterio del ingeniero revisor, {String.Join(" y ", partes)}."
        End If
        txt &= $" {If(d.NProtX = 1, "Resulta 1 muro protagónico", $"Resultan {d.NProtX} muros protagónicos")} de {d.NMurosX} en X, con el {Pct(d.PctVProtX, 0)} del cortante, " &
               $"y {d.NProtY} de {d.NMurosY} en Y, con el {Pct(d.PctVProtY, 0)}."
        Dim bajos As New List(Of String)
        If d.NMurosX > 0 AndAlso d.PctVProtX < cr.Minimo - 0.0005 Then bajos.Add("X")
        If d.NMurosY > 0 AndAlso d.PctVProtY < cr.Minimo - 0.0005 Then bajos.Add("Y")
        If bajos.Count > 0 Then txt &= $" En {UnirConY(bajos)} el grupo queda por debajo del {PctCorto(cr.Minimo)} del cortante."
        Return txt
    End Function

    ' ── Espesores ────────────────────────────────────────────────────────────
    Public Shared Function DescribirGrupo(g As EspesoresGrupo) As String
        If Double.IsNaN(g.TwBase) Then Return ""
        Dim quien = $"los muros {If(g.Protagonicos, "protagónicos", "no protagónicos")} en dirección {g.Direccion}"
        Dim txt = $"{quien} tienen {N(g.TwBase)} m en la base"
        If g.Reducciones.Count = 0 Then Return txt & " y lo mantienen en toda la altura"
        Dim reds = g.Reducciones.Select(Function(r) $"{N(r.Key)} m a partir del piso {r.Value}").ToList()
        Return txt & ", con reducción a " & UnirConY(reds)
    End Function

    Public Shared Function Espesores(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        Dim grupos = d.Espesores.Where(Function(g) Not Double.IsNaN(g.TwBase)).
                                 OrderByDescending(Function(g) g.Protagonicos).ThenBy(Function(g) g.Direccion).ToList()
        If grupos.Count = 0 Then
            s.Texto = "No hay espesores de planos en las secciones de los muros."
            Return s
        End If
        s.Verificacion = VerificacionInforme.Informativo
        Dim prot = grupos.Where(Function(g) g.Protagonicos).ToList()
        s.Resultado = If(prot.Count > 0, String.Join(" · ", prot.Select(Function(g) $"{g.Direccion}: {N(g.TwBase)} m")), "")
        Dim frases = grupos.Select(Function(g) DescribirGrupo(g)).Where(Function(t) t <> "").
                            Select(Function(f) Char.ToUpper(f(0)) & f.Substring(1)).ToList()
        s.Texto = String.Join(". ", frases) & "."
        Return s
    End Function

    ' ── Factor de forma ──────────────────────────────────────────────────────
    ''' <summary>
    ''' BL/BT describe la forma y, desde FACTOR_FORMA_ADVERTENCIA, se resalta una advertencia. La torsión
    ''' no se deduce de la forma: se lee de Δmáx/Δprom por piso (NSR-10 Tabla A.3-6). La plantilla decía que
    ''' una planta alargada tiene baja probabilidad de torsión; se retiró (ingeniero, 2026-12-10).
    ''' </summary>
    Public Shared Function FactorForma(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        If d.FactorForma <= 0 Then
            s.Texto = "Sin dato: ejecute el cálculo del módulo de muros para obtener la geometría en planta."
            Return s
        End If
        s.Verificacion = VerificacionInforme.Informativo
        s.Resultado = "BL/BT = " & N(d.FactorForma)
        Dim alargada = d.FactorForma > FACTOR_FORMA_ALARGADA
        Dim dims = If(d.LargoX > 0 AndAlso d.LargoY > 0, $" ({N(d.LargoX, 1)} m en X × {N(d.LargoY, 1)} m en Y)", "")
        Dim lineas As New List(Of String) From {
            $"La relación entre la dimensión mayor y la menor de la huella del edificio en planta{dims} es {N(d.FactorForma)}: " &
            If(alargada, $"la planta es alargada (mayor que {N(FACTOR_FORMA_ALARGADA, 1)}).",
                         $"la planta es compacta (no mayor que {N(FACTOR_FORMA_ALARGADA, 1)}).")}
        If EsMuyAlargada(d) Then lineas.Add(AdvertenciaForma(d))
        lineas.Add(Torsion(d))
        s.Texto = String.Join(vbCrLf, lineas)
        Return s
    End Function

    Public Shared Function EsMuyAlargada(d As DatosInformeEstado) As Boolean
        Return Math.Round(d.FactorForma, 2) >= FACTOR_FORMA_ADVERTENCIA
    End Function

    Private Shared Function AdvertenciaForma(d As DatosInformeEstado) As String
        Return $"{PREFIJO_ADVERTENCIA} la relación BL/BT = {N(d.FactorForma)} es muy alta (≥ {N(FACTOR_FORMA_ADVERTENCIA, 1)}). Se recomienda " &
               "verificar la hipótesis de diafragma rígido, la distribución de muros en los extremos de la dirección larga y el " &
               "efecto de la torsión accidental, y evaluar si conviene una junta."
    End Function

    Public Shared Function MaxTorsion(l As IList(Of TorsionPiso)) As TorsionPiso
        If l Is Nothing OrElse l.Count = 0 Then Return Nothing
        Return l.OrderByDescending(Function(x) x.Relacion).First()
    End Function

    ''' <summary>Se decide con 2 decimales: lo que se imprime es lo que se compara.</summary>
    Public Shared Function EsIrregularTorsion(t As TorsionPiso) As Boolean
        Return t IsNot Nothing AndAlso Math.Round(t.Relacion, 2) > MurosTorsionService.LIMITE_IRREGULAR
    End Function

    ''' <summary>Lectura preliminar de irregularidad torsional, NSR-10 Tabla A.3-6 (1aP y 1bP).</summary>
    Public Shared Function Torsion(d As DatosInformeEstado) As String
        Dim tx = MaxTorsion(d.TorsionX), ty = MaxTorsion(d.TorsionY)
        If tx Is Nothing AndAlso ty Is Nothing Then
            Return "La torsión no se evaluó: falta en el proyecto la tabla Story Max Over Avg Displacements de ETABS con casos de sismo."
        End If
        Dim partes As New List(Of String), juicios As New List(Of String)
        For Each par In {Tuple.Create("X", tx), Tuple.Create("Y", ty)}
            If par.Item2 Is Nothing Then Continue For
            partes.Add($"{N(par.Item2.Relacion)} en {par.Item1} (piso {par.Item2.Piso}, {par.Item2.Caso})")
            Dim r = Math.Round(par.Item2.Relacion, 2)
            If r > MurosTorsionService.LIMITE_EXTREMA Then
                juicios.Add($"en {par.Item1} supera {N(MurosTorsionService.LIMITE_EXTREMA, 1)}: irregularidad torsional extrema (tipo 1bP)")
            ElseIf r > MurosTorsionService.LIMITE_IRREGULAR Then
                juicios.Add($"en {par.Item1} supera {N(MurosTorsionService.LIMITE_IRREGULAR, 1)}: irregularidad torsional (tipo 1aP)")
            End If
        Next
        Dim txt = $"Torsión (NSR-10 Tabla A.3-6, lectura preliminar): la relación entre la deriva máxima y la promedio del piso llega a {UnirConY(partes)}; "
        If juicios.Count > 0 Then
            txt &= String.Join("; ", juicios) & "."
        Else
            txt &= $"no supera {N(MurosTorsionService.LIMITE_IRREGULAR, 1)}, por lo que no hay indicio de irregularidad torsional."
        End If
        If tx Is Nothing OrElse ty Is Nothing Then txt &= $" Sin dato en {If(tx Is Nothing, "X", "Y")}."
        Return txt & " Es válida si los casos del modelo incluyen la torsión accidental."
    End Function

    ' ── Resumen ALR por grupos ───────────────────────────────────────────────
    Public Shared Function ResumenALR(d As DatosInformeEstado) As SeccionRedactada
        Dim s As New SeccionRedactada
        If d.ALR.Count = 0 Then
            s.Texto = "Sin dato."
            Return s
        End If
        Dim prot = d.ALR.Where(Function(a) a.Protagonico).ToList()
        Dim comp = d.ALR.Where(Function(a) Not a.Protagonico).ToList()
        Dim partes As New List(Of String)
        If prot.Count > 0 Then
            partes.Add($"en los muros protagónicos la carga axial máxima es {Pct(prot.Max(Function(a) a.ALR_G), 1)} de f'c·Ag en condición " &
                       $"estática (gravitacional) y {Pct(prot.Max(Function(a) a.ALR_D), 1)} en condición dinámica")
        End If
        If comp.Count > 0 Then
            partes.Add($"en los demás muros, {Pct(comp.Max(Function(a) a.ALR_G), 1)} y {Pct(comp.Max(Function(a) a.ALR_D), 1)}, respectivamente")
        End If
        s.Texto = "En general, " & String.Join("; ", partes) & "."
        s.Resultado = If(prot.Count > 0, $"Prot.: {Pct(prot.Max(Function(a) a.ALR_D), 1)}", "")
        s.Verificacion = ALR(d).Verificacion
        Return s
    End Function

    ' ── Análisis preliminar y recomendaciones ────────────────────────────────
    ''' <summary>Viñetas que ARCO propone a partir de los datos; el ingeniero las edita o agrega las suyas.</summary>
    Public Shared Function Recomendaciones(d As DatosInformeEstado) As List(Of String)
        Dim l As New List(Of String)
        Dim esp = Espesores(d)
        If esp.Verificacion <> VerificacionInforme.SinDato Then l.Add("En cuanto a espesores: " & Char.ToLower(esp.Texto(0)) & esp.Texto.Substring(1))
        Dim axial = ALR(d)
        If axial.Verificacion <> VerificacionInforme.SinDato Then l.Add(axial.Texto)
        Dim der = Derivas(d)
        If der.Verificacion = VerificacionInforme.NoCumple Then
            l.Add("Las derivas no cumplen el límite de la NSR-10 en todas las condiciones analizadas: se recomienda rigidizar " &
                  "la estructura (aumentar el espesor o la longitud de los muros protagónicos de la dirección que gobierna).")
        ElseIf der.Verificacion = VerificacionInforme.Cumple Then
            l.Add("Las derivas cumplen el límite de la NSR-10 en ambas direcciones.")
        End If
        If d.FactorForma > 0 AndAlso EsMuyAlargada(d) Then l.Add(AdvertenciaForma(d))
        If EsIrregularTorsion(MaxTorsion(d.TorsionX)) OrElse EsIrregularTorsion(MaxTorsion(d.TorsionY)) Then
            l.Add(Torsion(d) & " Se recomienda confirmar el valor de φp usado para R y revisar la ubicación de los muros.")
        End If
        Return l
    End Function

    Private Shared Function UnirConY(xs As IList(Of String)) As String
        If xs.Count = 0 Then Return ""
        If xs.Count = 1 Then Return xs(0)
        Return String.Join(", ", xs.Take(xs.Count - 1)) & " y " & xs.Last()
    End Function

End Class
