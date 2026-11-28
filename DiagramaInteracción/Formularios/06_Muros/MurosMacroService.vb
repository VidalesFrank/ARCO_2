Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  MurosMacroService — piezas de los macroparámetros del módulo de muros que
'  antes vivían dentro de Form_06_PagMuros.Obtencion_Macroparametros.
'
'  Correcciones del 2026-11-27 (cada una cubierta por MurosMacroTests):
'   • Número de pisos: proyecto.Info.NPisos NO se asigna en ningún lado (no hay
'     campo en la UI ni lo llena el e2k); la única asignación era un
'     "NPisos = 20" olvidado en GraficarTwAltura. IM = densidad / NPisos salía
'     Infinity (÷0) o ÷20. Ahora se cuentan los pisos reales con muros.
'   • Cortante sísmico por muro (Vmax_S): se buscaba UNA combinación por un
'     nombre adivinado (primeros 3 caracteres con "S"), que con la convención
'     de la empresa ("(27_d) …OrtX…") no coincidía, y si no había ninguna
'     .Max() reventaba. Ahora usa las combinaciones de la fase "Sísmicas"
'     (ListA_Combinaciones_Sismo, que nadie leía) con sismo principal en la
'     dirección del muro.
'   • Menos de dos muros en una dirección o cortante total 0: ya no revientan.
' ════════════════════════════════════════════════════════════════════════════
Public Module MurosMacroService

    ''' <summary>Pisos distintos que tienen al menos una sección de muro.</summary>
    Public Function NumeroPisos(muros As IEnumerable(Of Muro)) As Integer
        If muros Is Nothing Then Return 0
        Return muros.Where(Function(m) m IsNot Nothing AndAlso m.Lista_Secciones IsNot Nothing).
                     SelectMany(Function(m) m.Lista_Secciones).
                     Where(Function(s) s IsNot Nothing AndAlso Not String.IsNullOrEmpty(s.Piso)).
                     Select(Function(s) s.Piso).
                     Distinct(StringComparer.OrdinalIgnoreCase).Count()
    End Function

    ''' <summary>
    ''' Hw = altura real del muro (máx Z superior − mín Z inferior) y Ar = Hw / Lw.
    ''' Hasta 2026-11-27 Hw era la COTA superior absoluta (Coor_Z_Top de la última
    ''' sección), que solo es la altura si la base está en Z = 0. Hw entra en δu/hw
    ''' de c_lim (EB_C) y en el LV mínimo del elemento de borde: con base en cota
    ''' positiva c_lim salía no conservador. Si no hay cotas, deja lo que había.
    ''' </summary>
    Public Sub ActualizarAlturaYEsbeltez(m As Muro)
        If m Is Nothing Then Return
        Dim h = MurosFichaService.AlturaMuro(m)
        If Not Double.IsNaN(h) Then m.Hw = CSng(h)
        m.Ar = If(m.Lw > 0, m.Hw / m.Lw, 0)
    End Sub

    ''' <summary>
    ''' Combinaciones para el cortante sísmico de un muro en la dirección dada.
    ''' 1) las de la fase "Sísmicas" con sismo principal en esa dirección;
    ''' 2) si no hay, las de diseño con sismo en esa dirección (las mismas del c);
    ''' 3) si tampoco, lista vacía (Vmax_S = 0, "sin dato").
    ''' </summary>
    Public Function CombinacionesSismo(muros As cMuros, direccion As eDireccion) As List(Of String)
        If muros Is Nothing Then Return New List(Of String)()
        Dim objetivo = If(direccion = eDireccion.Y, MuroCombinacionesCService.eSismoPrincipal.Y,
                                                    MuroCombinacionesCService.eSismoPrincipal.X)
        Dim sismicas = If(muros.ListA_Combinaciones_Sismo, New List(Of String)()).
                       Where(Function(c) MuroCombinacionesCService.ClasificarCombinacion(c) = objetivo).ToList()
        If sismicas.Count > 0 Then Return sismicas
        Return muros.CombinacionesC(direccion)
    End Function

    ''' <summary>Máximo |V2| de la sección entre las combinaciones dadas; 0 si no hay.</summary>
    Public Function VmaxSeccion(sec As SeccionMuro, combos As IEnumerable(Of String)) As Single
        If sec Is Nothing OrElse sec.Lista_Combinaciones Is Nothing OrElse combos Is Nothing Then Return 0
        Dim setC As New HashSet(Of String)(combos)
        Dim vs = sec.Lista_Combinaciones.Where(Function(c) setC.Contains(c.Name)).Select(Function(c) Math.Abs(c.V2)).ToList()
        Return If(vs.Count > 0, vs.Max(), 0)
    End Function

    ''' <summary>Fracción parte / total; 0 si el total no es positivo (nunca NaN ni Infinity).</summary>
    Public Function Fraccion(parte As Single, total As Single) As Single
        If total <= 0 OrElse Single.IsNaN(total) Then Return 0
        Return parte / total
    End Function

    ''' <summary>
    ''' Clasifica protagónicos / complemento en una dirección. La lista viene
    ''' ordenada de mayor a menor %Vbasal. Los dos primeros son protagónicos;
    ''' desde el tercero sigue siéndolo mientras su % sea &gt; 75 % del anterior,
    ''' y desde el primer corte todos son complemento (regla de siempre, ahora
    ''' sin reventar con menos de dos muros ni con porcentajes en 0).
    ''' </summary>
    Public Sub ClasificarProtagonicos(ordenados As IList(Of Muro))
        If ordenados Is Nothing Then Return
        Dim corte As Boolean = False
        For i = 0 To ordenados.Count - 1
            If i < 2 Then
                ordenados(i).TipoMuro = eTipoMuro.Protagonico
                Continue For
            End If
            Dim previo = ordenados(i - 1).Porc_Vs
            If Not corte AndAlso previo > 0 AndAlso ordenados(i).Porc_Vs / previo > 0.75F Then
                ordenados(i).TipoMuro = eTipoMuro.Protagonico
            Else
                ordenados(i).TipoMuro = eTipoMuro.Complemento
                corte = True
            End If
        Next
    End Sub

End Module
