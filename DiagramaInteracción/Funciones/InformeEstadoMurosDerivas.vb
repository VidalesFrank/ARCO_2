Imports System.Runtime.Serialization

''' <summary>Un piso del perfil de derivas del informe. Derivas en fracción (0.008 = 0.8 %); NaN = sin dato.</summary>
<Serializable>
Public Class FilaDerivaInforme
    Public Piso As String = ""
    Public Z As Double
    Public X As Double = Double.NaN
    Public Y As Double = Double.NaN
    ''' <summary>Modelo fisurado (E·Icr), SIN el factor 0.7.</summary>
    Public CrX As Double = Double.NaN
    Public CrY As Double = Double.NaN
End Class

''' <summary>
''' Perfil de derivas que usa el Informe de Estado: el que ARCO lee de ETABS (tabla de
''' desplazamientos guardada o Story Drifts, y el modelo fisurado del menú Derivas), que el
''' ingeniero puede revisar y corregir en el diálogo del informe. Se guarda en el proyecto
''' (cMuros.PerfilDerivasInforme) solo si se editó; Nothing = leer siempre de ETABS.
''' </summary>
<Serializable>
Public Class PerfilDerivasInforme
    ''' <summary>De dónde salió el perfil original ("desplazamientos de piso", "Story Drifts"…).</summary>
    Public Fuente As String = ""
    ''' <summary>True si el ingeniero cambió algún valor respecto a lo leído de ETABS.</summary>
    Public Editado As Boolean
    Public Filas As New List(Of FilaDerivaInforme)

    <OnDeserialized>
    Private Sub AlDeserializar(ctx As StreamingContext)
        If Filas Is Nothing Then Filas = New List(Of FilaDerivaInforme)
        If Fuente Is Nothing Then Fuente = ""
    End Sub

    Public ReadOnly Property TieneDatos As Boolean
        Get
            Return Filas.Any(Function(f) Not Double.IsNaN(f.X) OrElse Not Double.IsNaN(f.Y))
        End Get
    End Property

    ''' <summary>Arma el perfil (un renglón por piso, de abajo hacia arriba) con lo que ARCO leyó del proyecto.</summary>
    Public Shared Function DesdeDatos(d As DatosInformeEstado) As PerfilDerivasInforme
        Dim p As New PerfilDerivasInforme With {.Fuente = If(d.FuenteDerivas, "")}
        Dim porPiso As New Dictionary(Of String, FilaDerivaInforme)(StringComparer.OrdinalIgnoreCase)
        Dim fila = Function(x As DerivaInforme) As FilaDerivaInforme
                       Dim clave = If(x.Piso, "")
                       Dim f As FilaDerivaInforme = Nothing
                       If Not porPiso.TryGetValue(clave, f) Then
                           f = New FilaDerivaInforme With {.Piso = clave, .Z = x.Z}
                           porPiso(clave) = f
                       End If
                       Return f
                   End Function
        For Each x In d.DerivasX : fila(x).X = x.Deriva : Next
        For Each x In d.DerivasY : fila(x).Y = x.Deriva : Next
        For Each x In d.DerivasCrX : fila(x).CrX = x.Deriva : Next
        For Each x In d.DerivasCrY : fila(x).CrY = x.Deriva : Next
        p.Filas = porPiso.Values.OrderBy(Function(f) f.Z).ToList()
        Return p
    End Function

    ''' <summary>Reemplaza las derivas de los datos del informe por las de este perfil.</summary>
    Public Sub AplicarA(d As DatosInformeEstado)
        Dim orden = Filas.Where(Function(f) f IsNot Nothing).OrderBy(Function(f) f.Z).ToList()
        Dim lista = Function(sel As Func(Of FilaDerivaInforme, Double)) As List(Of DerivaInforme)
                        Return orden.Where(Function(f) Not Double.IsNaN(sel(f))).
                                     Select(Function(f) New DerivaInforme With {.Piso = f.Piso, .Z = f.Z, .Deriva = sel(f)}).ToList()
                    End Function
        d.DerivasX = lista(Function(f) f.X)
        d.DerivasY = lista(Function(f) f.Y)
        d.DerivasCrX = lista(Function(f) f.CrX)
        d.DerivasCrY = lista(Function(f) f.CrY)
        If Not TieneDatos Then
            d.FuenteDerivas = ""
        ElseIf Editado Then
            d.FuenteDerivas = If(String.IsNullOrEmpty(Fuente), "perfil ingresado por el ingeniero",
                                 Fuente & ", revisado por el ingeniero")
        Else
            d.FuenteDerivas = Fuente
        End If
    End Sub

    Public Function Clonar() As PerfilDerivasInforme
        Return New PerfilDerivasInforme With {
            .Fuente = Fuente, .Editado = Editado,
            .Filas = Filas.Select(Function(f) New FilaDerivaInforme With {
                .Piso = f.Piso, .Z = f.Z, .X = f.X, .Y = f.Y, .CrX = f.CrX, .CrY = f.CrY}).ToList()}
    End Function
End Class

''' <summary>
''' Perfiles de deriva entre los que se elige en el Reporte Inicial: los que trae el JSON del plugin NSR-10
''' (cParametrosSismicos.PerfilDeriva_Elastico/Fisurado, uno por modo de medir) y la tabla de ETABS del
''' proyecto. Hasta 2026-12-10 los del plugin se importaban pero el reporte no los leía.
''' </summary>
Public NotInheritable Class PerfilesDeriva
    Public Const ETABS As String = "Etabs"
    Private Shared ReadOnly Orden As String() = {"Tangente", "Entrepiso", "CentroMasa", "Verticales"}

    Public Shared Function Nombre(clave As String) As String
        Select Case If(clave, "").ToUpperInvariant()
            Case "CENTROMASA" : Return "Centro de masa"
            Case "ETABS" : Return "Tabla de ETABS del proyecto"
            Case Else : Return If(clave, "")
        End Select
    End Function

    ''' <summary>Cómo se cita en el reporte.</summary>
    Public Shared Function Cita(clave As String) As String
        Dim medida As String
        Select Case If(clave, "").ToUpperInvariant()
            Case "TANGENTE" : medida = "deriva tangente"
            Case "ENTREPISO" : medida = "deriva de entrepiso"
            Case "CENTROMASA" : medida = "deriva en el centro de masa"
            Case "VERTICALES" : medida = "deriva en las verticales"
            Case Else : medida = "perfil " & clave
        End Select
        Return "plugin NSR-10 para ETABS, " & medida
    End Function

    ''' <summary>Modos del plugin con derivas (elásticas o fisuradas), en orden fijo.</summary>
    Public Shared Function Disponibles(ps As cParametrosSismicos) As List(Of String)
        Dim claves As New List(Of String)
        For Each snap In {ps?.PerfilDeriva_Elastico, ps?.PerfilDeriva_Fisurado}
            If snap?.Perfiles Is Nothing Then Continue For
            For Each k In snap.Perfiles.Keys
                If claves.Contains(k, StringComparer.OrdinalIgnoreCase) Then Continue For
                If Puntos(snap, k, True).Count + Puntos(snap, k, False).Count > 0 Then claves.Add(k)
            Next
        Next
        Return claves.OrderBy(Function(k)
                                  Dim i = Array.FindIndex(Orden, Function(o) o.Equals(k, StringComparison.OrdinalIgnoreCase))
                                  Return If(i < 0, Orden.Length, i)
                              End Function).ToList()
    End Function

    ''' <summary>El elegido por el ingeniero; si no ha elegido (o ya no existe), el preferido del plugin, y si el
    ''' proyecto no trae perfiles del plugin, la tabla de ETABS.</summary>
    Public Shared Function Elegido(cm As cMuros, ps As cParametrosSismicos) As String
        If String.Equals(cm?.Opt_Deriva_Perfil, ETABS, StringComparison.OrdinalIgnoreCase) Then Return ETABS
        Dim disp = Disponibles(ps)
        For Each clave In {cm?.Opt_Deriva_Perfil, ps?.ModoDerivaPreferido}
            Dim hallado = disp.Find(Function(x) x.Equals(If(clave, ""), StringComparison.OrdinalIgnoreCase))
            If hallado IsNot Nothing Then Return hallado
        Next
        Return If(disp.FirstOrDefault(), ETABS)
    End Function

    ''' <summary>Derivas de un modo, una por piso (el plugin puede traer varias filas por piso: se toma la mayor),
    ''' de abajo hacia arriba.</summary>
    Public Shared Function Puntos(snap As cPerfilDerivaSnapshot, modo As String, enX As Boolean,
                                  Optional pisos As IList(Of MurosAlturaService.PisoAltura) = Nothing) As List(Of DerivaInforme)
        Dim r As New List(Of DerivaInforme)
        If snap?.Perfiles Is Nothing Then Return r
        Dim perfil = snap.Perfiles.Where(Function(kv) kv.Key.Equals(modo, StringComparison.OrdinalIgnoreCase)).Select(Function(kv) kv.Value).FirstOrDefault()
        Dim lista = If(enX, perfil?.X, perfil?.Y)
        If lista Is Nothing Then Return r
        Dim k = 0
        For Each g In lista.Where(Function(p) p IsNot Nothing AndAlso p.Razon.HasValue AndAlso Not String.IsNullOrWhiteSpace(p.Piso)).
                            GroupBy(Function(p) p.Piso.Trim(), StringComparer.OrdinalIgnoreCase)
            k += 1
            Dim conZ = g.FirstOrDefault(Function(p) p.Elevacion.HasValue)
            Dim piso = pisos?.FirstOrDefault(Function(q) String.Equals(q.Nombre, g.Key, StringComparison.OrdinalIgnoreCase))
            Dim z As Double = k
            If conZ IsNot Nothing Then
                z = conZ.Elevacion.Value
            ElseIf piso IsNot Nothing Then
                z = piso.ZTop
            End If
            r.Add(New DerivaInforme With {.Piso = g.Key, .Z = z, .Deriva = g.Max(Function(p) Math.Abs(p.Razon.Value))})
        Next
        Return r.OrderBy(Function(x) x.Z).ToList()
    End Function

    ''' <summary>Opción del selector con sus máximos, para comparar sin cargarla: "Tangente — elástico 1,31 / 1,18 % · fisurado …".</summary>
    Public Shared Function Describir(clave As String, ps As cParametrosSismicos) As String
        If clave = ETABS Then Return Nombre(clave)
        Dim maximo = Function(snap As cPerfilDerivaSnapshot, enX As Boolean) As String
                         Dim l = Puntos(snap, clave, enX)
                         Return If(l.Count = 0, "—", InformeEstadoMurosRedaccion.N(l.Max(Function(p) p.Deriva) * 100))
                     End Function
        Dim partes As New List(Of String)
        For Each m In {Tuple.Create("elástico", ps?.PerfilDeriva_Elastico), Tuple.Create("fisurado", ps?.PerfilDeriva_Fisurado)}
            If Puntos(m.Item2, clave, True).Count + Puntos(m.Item2, clave, False).Count = 0 Then
                partes.Add("sin " & m.Item1)
            Else
                partes.Add($"{m.Item1} X {maximo(m.Item2, True)} / Y {maximo(m.Item2, False)} %")
            End If
        Next
        Return $"{Nombre(clave)} — {String.Join(" · ", partes)}"
    End Function
End Class
