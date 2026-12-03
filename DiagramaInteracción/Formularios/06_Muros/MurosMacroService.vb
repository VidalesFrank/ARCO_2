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

    ''' <summary>
    ''' Área de muros (ΣAg = tw·Lw) en la dirección dada, medida en la sección de BASE de cada
    ''' muro (menor Coor_Z_Bot), con la geometría de planos (= la del modelo si no se editó).
    ''' Hasta 2026-12-03 se usaba la última sección de la lista, que no siempre es la de base.
    ''' </summary>
    Public Function AreaMurosBase(muros As IEnumerable(Of Muro), dirr As eDireccion) As Double
        If muros Is Nothing Then Return 0
        Dim total As Double = 0
        For Each m In muros.Where(Function(x) x IsNot Nothing AndAlso x.Direccion = dirr)
            Dim b = MurosFichaService.SeccionBase(m)
            If b Is Nothing Then Continue For
            Dim tw = If(b.tw_Planos > 0, b.tw_Planos, b.tw_Model)
            Dim lw = If(b.Lw_Planos > 0, b.Lw_Planos, b.Lw_Model)
            total += CDbl(tw) * lw
        Next
        Return total
    End Function

    ''' <summary>
    ''' Densidad = ΣAg base / área en planta; IM = densidad / pisos. ÚNICA definición: la usan
    ''' los macroparámetros, la ficha del dashboard y el informe de estado. Se calcula con el
    ''' área ACTUAL (antes quedaba guardada con el área que hubiera al pulsar Calcular, y si el
    ''' área se escribía después la densidad seguía en 0).
    ''' </summary>
    Public Sub ActualizarDensidades(cm As cMuros, areaPlanta As Double)
        If cm Is Nothing OrElse cm.Lista_Muros Is Nothing Then Return
        Dim nPisos = NumeroPisos(cm.Lista_Muros)
        cm.Densidad_X = Fraccion(CSng(AreaMurosBase(cm.Lista_Muros, eDireccion.X)), CSng(areaPlanta))
        cm.Densidad_Y = Fraccion(CSng(AreaMurosBase(cm.Lista_Muros, eDireccion.Y)), CSng(areaPlanta))
        cm.IM_X = Fraccion(cm.Densidad_X, nPisos)
        cm.IM_Y = Fraccion(cm.Densidad_Y, nPisos)
    End Sub

    ''' <summary>
    ''' Lee un número aceptando punto o coma decimal, sin depender de la configuración regional
    ''' ("350.5" y "350,5" → 350.5). Con los dos separadores, el último es el decimal.
    ''' </summary>
    Public Function LeerNumero(texto As String, ByRef valor As Double) As Boolean
        valor = 0
        If String.IsNullOrWhiteSpace(texto) Then Return False
        Dim t = texto.Trim().Replace(" ", "")
        Dim iP = t.LastIndexOf("."c), iC = t.LastIndexOf(","c)
        If iP >= 0 AndAlso iC >= 0 Then
            If iC > iP Then t = t.Replace(".", "").Replace(","c, "."c) Else t = t.Replace(",", "")
        Else
            t = t.Replace(","c, "."c)
        End If
        Return Double.TryParse(t, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, valor)
    End Function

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
