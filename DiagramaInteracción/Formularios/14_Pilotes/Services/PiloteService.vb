''' <summary>
''' Servicio de cálculo del módulo de Pilotes. Pura lógica sin dependencias
''' de UI — testeable desde ARCO.Tests. Mismo patrón que ZapataService y
''' PilaService: funciones estáticas, estado en los modelos.
'''
''' Algoritmo central: cabezal rígido con flexión biaxial y tensor de inercia
''' completo (Σuv puede ser distinto de cero en formas irregulares).
''' </summary>
Public Module PiloteService

    ''' <summary>
    ''' Subir en 1 cuando un cambio de criterio altere los resultados (ver PilaService.VERSION_CALCULO).
    '''   1 (2026-12-17): servicio/diseño, flexo con todas las combinaciones, refuerzo por definir, pilas.
    '''   2 (2026-12-17): nodo superior del dado con confinamiento √(A2/A1).
    '''   3 (2026-12-17): flexo del pilote = menor entre corte horizontal y recta diagonal, como en Pilas.
    ''' </summary>
    Public Const VERSION_CALCULO As Integer = 3

    Public Const UMBRAL_CD As Double = 0.90

    ''' <summary>
    ''' Resultado del cálculo para una sola combinación.
    ''' </summary>
    Public Class ResultadoCombinacion
        Public Property LoadCase As String = ""
        ''' <summary>Fuerza en cada pilote [kN]. + = compresión.</summary>
        Public Property Fuerzas As Double()
        Public Property Pu_Max As Double
        Public Property Pu_Min As Double
        ''' <summary>Fuerza horizontal total sobre el dado [kN].</summary>
        Public Property V_Total As Double
    End Class

    ''' <summary>Resultado agregado de un dado para todas sus combinaciones.</summary>
    Public Class ResultadoDado
        Public Property Pu_Max_Compresion As Double
        Public Property Pu_Min_Traccion As Double
        Public Property Combo_Gob_Compresion As String = ""
        Public Property Combo_Gob_Traccion As String = ""
        Public Property CD_Compresion As Double
        ''' <summary>
        ''' C/D en tracción. 0 (sentinela "no aplica") si no hay combinación con
        ''' Pu_Min &lt; 0. Igual regla que PilaService.MinChequeoEsfuerzos.
        ''' </summary>
        Public Property CD_Traccion As Double
        ''' <summary>Combinaciones de DISEÑO (∪ tracción): dado y resistencia del pilote.</summary>
        Public Property PorCombinacion As New List(Of ResultadoCombinacion)
        ''' <summary>Combinaciones de SERVICIO: capacidad del suelo (Qc, Qt, Qlat). Sin clasificar = las mismas de PorCombinacion.</summary>
        Public Property PorCombinacionServicio As New List(Of ResultadoCombinacion)
        Public Property Ps_Max As Double
        Public Property Ps_Min As Double
        Public Property Combo_Gob_Servicio As String = ""
        ''' <summary>Excentricidad columna − centroide de pilotes, ejes locales del dado [m].</summary>
        Public Property Excentricidad_X As Double
        Public Property Excentricidad_Y As Double

        ''' <summary>Cortante horizontal máximo por pilote [kN] y su combinación.</summary>
        Public Property Vu_Pilote_Max As Double
        Public Property Combo_Gob_Lateral As String = ""
        ''' <summary>Qlat_Admisible / V (peor pilote y combinación). 0 = no aplica.</summary>
        Public Property CD_Lateral As Double
        ''' <summary>φVc / V (peor pilote y combinación). 0 = no aplica.</summary>
        Public Property CD_Cortante_Pilote As Double

        ''' <summary>
        ''' Resumen pilote por pilote: cada entrada es el máx/mín que ve ese
        ''' pilote individual a lo largo de TODAS las combinaciones, con el
        ''' nombre del combo gobernante y el C/D individual del pilote.
        ''' Es la vista "qué P llega a cada pilote y quién lo controla".
        ''' </summary>
        Public Property PorPilote As New List(Of ResumenPilote)
    End Class

    ''' <summary>
    ''' Resultado agregado por pilote individual dentro de un dado. Dice cuánta
    ''' carga ve ese pilote en el peor caso de compresión y en el peor de
    ''' tracción, y cuál combinación disparó cada uno.
    ''' </summary>
    Public Class ResumenPilote
        ''' <summary>Índice del pilote en TipoDado.Pilotes (0-based).</summary>
        Public Property Indice As Integer
        ''' <summary>Número 1-based para mostrar al usuario (P1, P2, …).</summary>
        Public Property Numero As Integer
        Public Property X_Local As Double
        Public Property Y_Local As Double
        Public Property NombreTipoPilote As String = ""
        Public Property Pu_Max As Double
        Public Property Combo_Max As String = ""
        Public Property Pu_Min As Double
        Public Property Combo_Min As String = ""
        ''' <summary>Máx/mín con las combinaciones de servicio: lo que se compara con Qc y Qt.</summary>
        Public Property Ps_Max As Double
        Public Property Ps_Min As Double
        ''' <summary>C/D individual del pilote en compresión (0 = no aplica).</summary>
        Public Property CD_Compresion As Double
        ''' <summary>C/D individual del pilote en tracción (0 = no aplica).</summary>
        Public Property CD_Traccion As Double
    End Class

    ''' <summary>
    ''' Fuerza axial en cada pilote bajo cabezal rígido. Resuelve el sistema
    ''' acoplado si el tensor de inercia tiene Σuv ≠ 0.
    '''
    ''' Cargas en SISTEMA LOCAL del dado (el caller rota M_x, M_y antes de llamar
    ''' si AnguloPlanta ≠ 0). Convenciones:
    '''   P  > 0 = compresión sobre el dado
    '''   M_x = momento alrededor del eje X local → genera gradiente en Y
    '''   M_y = momento alrededor del eje Y local → genera gradiente en X
    '''
    ''' Para un grupo con n pilotes en posiciones (x_i, y_i) locales:
    '''   u_i = x_i − x̄,  v_i = y_i − ȳ
    '''   Tensor I = [[Σu², Σuv], [Σuv, Σv²]],  det = Σu²·Σv² − (Σuv)²
    '''   [a]     1   [ Σv²   −Σuv] [M_y]
    '''   [b]  = ─── [−Σuv    Σu² ] [M_x]
    '''              det
    '''   P_i = P/n + a·u_i + b·v_i
    ''' </summary>
    Public Function CalcularFuerzaPilotes(pilotes As IList(Of PilotePosicion),
                                          P As Double, M_x As Double, M_y As Double) As Double()
        If pilotes Is Nothing OrElse pilotes.Count = 0 Then
            Return New Double() {}
        End If

        Dim n = pilotes.Count
        Dim resultado(n - 1) As Double

        Dim tensor = DadoGeometria.TensorInerciaGrupo(pilotes)
        Dim centro = tensor.Centroide

        Dim a As Double = 0, b As Double = 0
        If Not tensor.Singular Then
            ' [a]   1   [ Σv²   −Σuv] [M_y]
            ' [b] = ─── [−Σuv    Σu² ] [M_x]
            '          det
            a = (tensor.Svv * M_y - tensor.Suv * M_x) / tensor.Determinante
            b = (-tensor.Suv * M_y + tensor.Suu * M_x) / tensor.Determinante
        ElseIf tensor.Suu + tensor.Svv > 1.0E-12 Then
            ' Pilotes EN LÍNEA (dado de 2 pilotes, o una fila): el tensor es
            ' singular pero el grupo sí resiste el momento a lo largo de la
            ' línea. Dirección de la línea φ = ½·atan2(2Σuv, Σu² − Σv²);
            ' s_i = u_i·cosφ + v_i·sinφ, Σs² = Σu² + Σv².
            '   P_i = P/n + k·s_i,  k = (M_y·cosφ + M_x·sinφ) / Σs²
            ' El momento perpendicular a la línea no lo toma un cabezal rígido
            ' sobre una sola fila (lo toman las vigas de amarre): no se reparte.
            ' Antes del 2026-12-14 este caso anulaba TODO el momento.
            Dim phi = 0.5 * Math.Atan2(2 * tensor.Suv, tensor.Suu - tensor.Svv)
            Dim cs = Math.Cos(phi), sn = Math.Sin(phi)
            Dim k = (M_y * cs + M_x * sn) / (tensor.Suu + tensor.Svv)
            a = k * cs
            b = k * sn
        End If

        For i = 0 To n - 1
            Dim u = pilotes(i).X_Local - centro.X
            Dim v = pilotes(i).Y_Local - centro.Y
            resultado(i) = P / n + a * u + b * v
        Next

        Return resultado
    End Function

    ''' <summary>
    ''' Rota el par (Mx, My) global al sistema local de un dado girado
    ''' AnguloPlanta grados antihorario. Vectorialmente, los momentos son
    ''' pseudo-vectores en el plano horizontal, por lo que la misma matriz
    ''' de rotación 2D aplica.
    ''' </summary>
    Public Function RotarMomentoAGlobalALocal(Mx As Double, My As Double,
                                              anguloGrados As Double) As Tuple(Of Double, Double)
        Dim rad = anguloGrados * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Dim mxL = Mx * cs + My * sn
        Dim myL = -Mx * sn + My * cs
        Return Tuple.Create(mxL, myL)
    End Function

    ''' <summary>
    ''' Peso del dado + suelo encima [kN] si el contenedor lo pide
    ''' (UsarPesoEstabilizante); 0 si no. Actúa en el centroide del polígono.
    ''' </summary>
    Public Function PesoEstabilizante(tipoDado As TipoDado, contenedor As cPilotes) As Double
        If tipoDado Is Nothing OrElse contenedor Is Nothing OrElse Not contenedor.UsarPesoEstabilizante Then Return 0
        Dim area = DadoGeometria.AreaPoligono(tipoDado.Poligono)
        Dim pesoDado = area * tipoDado.Espesor * 24.0                  ' γ_concreto = 24 kN/m³
        Dim pesoSuelo = area * Math.Max(0, contenedor.ProfundidadDesplante - tipoDado.Espesor) _
                        * contenedor.DensidadSuelo
        Return pesoDado + pesoSuelo
    End Function

    ''' <summary>
    ''' Cargas de una combinación llevadas al CENTROIDE DEL GRUPO DE PILOTES,
    ''' en ejes locales del dado (lo que espera CalcularFuerzaPilotes).
    '''   1. MX, MY de ETABS (globales) se rotan AnguloPlanta → ejes del dado.
    '''   2. FZ actúa en la columna (DadoCombinadoService.PuntoInsercion); el peso estabilizante
    '''      en el centroide del polígono. Trasladarlos al centroide de pilotes
    '''      (x̄, ȳ) agrega P·e con la convención de CalcularFuerzaPilotes:
    '''         M_y += P·(x_P − x̄)   (más compresión del lado +x)
    '''         M_x += P·(y_P − ȳ)   (más compresión del lado +y)
    ''' Antes del 2026-12-14 la carga se aplicaba en el centroide de pilotes
    ''' aunque la columna estuviera en otro punto: en dados asimétricos se
    ''' perdía el momento P·e (del lado no conservador).
    ''' Devuelve (P, M_x, M_y, ex, ey) con ex, ey = excentricidad de la columna.
    ''' </summary>
    Public Function CargasEnCentroideGrupo(dado As Dado, tipoDado As TipoDado,
                                           FZ As Double, MX As Double, MY As Double,
                                           pesoExtra As Double) As Double()
        Dim mLocal = RotarMomentoAGlobalALocal(MX, MY, If(dado IsNot Nothing, dado.AnguloPlanta, 0.0))
        Dim cg = DadoGeometria.CentroideGrupoPilotes(tipoDado.Pilotes)
        Dim cp = If(tipoDado.Poligono IsNot Nothing AndAlso tipoDado.Poligono.Count >= 3,
                    DadoGeometria.CentroidePoligono(tipoDado.Poligono), New Punto2D(0, 0))
        Dim ins = DadoCombinadoService.PuntoInsercion(dado, tipoDado)
        Dim ex = ins.X - cg.X
        Dim ey = ins.Y - cg.Y
        Dim P = FZ + pesoExtra
        Dim M_x = mLocal.Item1 + FZ * ey + pesoExtra * (cp.Y - cg.Y)
        Dim M_y = mLocal.Item2 + FZ * ex + pesoExtra * (cp.X - cg.X)
        Return New Double() {P, M_x, M_y, ex, ey}
    End Function

    ''' <summary>
    ''' Fuerza axial en cada pilote para una combinación: ÚNICA ruta (cálculo,
    ''' detalle y tooltip de la planta). Incluye rotación del dado y P·e.
    ''' </summary>
    Public Function FuerzasPilotesCombinacion(dado As Dado, tipoDado As TipoDado,
                                              combo As CombinacionDado,
                                              Optional pesoExtra As Double = 0) As Double()
        If tipoDado Is Nothing OrElse combo Is Nothing OrElse tipoDado.Pilotes.Count = 0 Then
            Return New Double() {}
        End If
        Dim c = CargasTotales(dado, tipoDado, combo, pesoExtra)
        Return CalcularFuerzaPilotes(tipoDado.Pilotes, c(0), c(1), c(2))
    End Function

    ''' <summary>
    ''' (P, M_x, M_y) de TODAS las columnas del dado en el centroide de pilotes,
    ''' ejes locales, incluido P·e.
    ''' </summary>
    Public Function CargasTotales(dado As Dado, tipoDado As TipoDado, combo As CombinacionDado,
                                  pesoExtra As Double) As Double()
        Dim c = CargasEnCentroideGrupo(dado, tipoDado, combo.FZ, combo.MX, combo.MY, pesoExtra)

        ' Dado combinado: se suman los demás apoyos, cada uno en su posición
        ' (P·e respecto al centroide de pilotes). El que no trae la combinación
        ' cuenta 0 (DadoCombinadoService lo avisa).
        If dado IsNot Nothing AndAlso dado.EsCombinado() Then
            Dim cg = DadoGeometria.CentroideGrupoPilotes(tipoDado.Pilotes)
            For Each ag In dado.ApoyosAgrupados
                Dim cb = ag.BuscarCombinacion(combo.LoadCase)
                If cb Is Nothing Then Continue For
                Dim pos = DadoCombinadoService.PosicionLocal(dado, tipoDado, ag.X_Global, ag.Y_Global)
                Dim mL = RotarMomentoAGlobalALocal(cb.MX, cb.MY, dado.AnguloPlanta)
                c(0) += cb.FZ
                c(1) += mL.Item1 + cb.FZ * (pos.Y - cg.Y)
                c(2) += mL.Item2 + cb.FZ * (pos.X - cg.X)
            Next
        End If
        Return c
    End Function

    ''' <summary>
    ''' Momento (M_x, M_y) [kN·m] que toma CADA pilote en una combinación, ejes
    ''' locales del dado: única definición (flexo, diagrama y pilas).
    '''   un solo pilote  → todo el momento, incluido P·e (no hay par de axiales)
    '''   grupo           → β_M · ΣM / n   (β_M = 0 si el dado es rígido)
    ''' </summary>
    Public Function MomentoPorPilote(dado As Dado, td As TipoDado, loadCase As String,
                                     contenedor As cPilotes) As Double()
        Dim n = td.Pilotes.Count
        If n = 1 Then
            Dim cb = If(dado.Combinaciones.FirstOrDefault(
                Function(x) String.Equals(x.LoadCase, loadCase, StringComparison.OrdinalIgnoreCase)),
                New CombinacionDado With {.LoadCase = loadCase})
            Dim c = CargasTotales(dado, td, cb, PesoEstabilizante(td, contenedor))
            Return {c(1), c(2)}
        End If
        If n = 0 OrElse dado.Beta_M <= 0 Then Return {0.0, 0.0}
        Dim mxT = 0.0, myT = 0.0
        For Each pc In DadoCombinadoService.PuntosDeCarga(dado, td)
            Dim cb = pc.BuscarCombinacion(loadCase)
            If cb Is Nothing Then Continue For
            Dim mL = RotarMomentoAGlobalALocal(cb.MX, cb.MY, dado.AnguloPlanta)
            mxT += mL.Item1 : myT += mL.Item2
        Next
        Return {dado.Beta_M * mxT / n, dado.Beta_M * myT / n}
    End Function

    ''' <summary>
    ''' Tipo de dado con que se calcula el apoyo: el asignado o, en el apoyo
    ''' directo sobre una pila, uno virtual de un solo pilote bajo la columna y
    ''' sin concreto (los chequeos del dado se omiten). Nothing = sin asignar.
    ''' </summary>
    Public Function DadoDeCalculo(d As Dado, contenedor As cPilotes) As TipoDado
        If d Is Nothing OrElse contenedor Is Nothing Then Return Nothing
        If Not d.EsApoyoDirecto() Then Return contenedor.BuscarTipoDado(d.NombreTipoDado)
        Dim tp = contenedor.BuscarTipoPilote(d.NombreTipoPila)
        If tp Is Nothing Then Return Nothing
        Dim td As New TipoDado With {.Nombre = "Pila " & tp.Nombre, .Espesor = 0}
        ' Contorno de la campana (o del fuste), solo para dibujarla: espesor 0, sin peso.
        Dim rc = Math.Max(tp.DiametroCampana, tp.Diametro) / 2
        td.Poligono = Enumerable.Range(0, 36).Select(
            Function(i) New Punto2D(rc * Math.Cos(i * Math.PI / 18), rc * Math.Sin(i * Math.PI / 18))).ToList()
        td.Pilotes = New List(Of PilotePosicion) From {New PilotePosicion(0, 0, tp.Nombre)}
        Return td
    End Function

    ''' <summary>
    ''' Combinaciones para la resistencia (servicio = False: diseño ∪ tracción) o
    ''' para el suelo (servicio = True). Sin clasificar por familias: la lista
    ''' única de antes para las dos; y sin lista, Nothing = todas.
    ''' </summary>
    Public Function SeleccionCombos(contenedor As cPilotes, servicio As Boolean) As HashSet(Of String)
        If contenedor Is Nothing Then Return Nothing
        If contenedor.TieneFamilias() Then
            Dim f = contenedor.Familias
            Dim l As IEnumerable(Of String) = If(servicio, f.Servicio(), f.Diseno().Concat(f.Traccion).ToList())
            Return New HashSet(Of String)(l, StringComparer.OrdinalIgnoreCase)
        End If
        If contenedor.ListA_Combinaciones_Design Is Nothing OrElse
           contenedor.ListA_Combinaciones_Design.Count = 0 Then Return Nothing
        Return New HashSet(Of String)(contenedor.ListA_Combinaciones_Design, StringComparer.OrdinalIgnoreCase)
    End Function

    Private Function Recorrer(dado As Dado, td As TipoDado, seleccion As HashSet(Of String),
                              pesoExtra As Double) As List(Of ResultadoCombinacion)
        Dim l As New List(Of ResultadoCombinacion)
        For Each combo In DadoCombinadoService.CombinacionesDelDado(dado)
            If seleccion IsNot Nothing AndAlso Not seleccion.Contains(combo.LoadCase) Then Continue For
            Dim fuerzas = FuerzasPilotesCombinacion(dado, td, combo, pesoExtra)
            l.Add(New ResultadoCombinacion With {
                .LoadCase = combo.LoadCase, .Fuerzas = fuerzas,
                .Pu_Max = fuerzas.Max(), .Pu_Min = fuerzas.Min(),
                .V_Total = DadoCombinadoService.CortanteHorizontal(dado, combo.LoadCase)})
        Next
        Return l
    End Function

    ''' <summary>
    ''' Evalúa todas las combinaciones del dado contra su TipoDado asignado.
    ''' Si usarPesoEstabilizante=True, el peso del dado y del suelo se suma
    ''' al P (compresión incrementa, tracción se reduce — lado seguro para
    ''' compresión, menos conservador para tracción, igual que en zapatas).
    ''' </summary>
    Public Function EvaluarDado(dado As Dado,
                                tipoDado As TipoDado,
                                tipoPiloteDefault As TipoPilote,
                                Optional contenedor As cPilotes = Nothing) As ResultadoDado

        Dim r As New ResultadoDado()
        If dado Is Nothing OrElse tipoDado Is Nothing OrElse tipoPiloteDefault Is Nothing Then
            Return r
        End If
        If tipoDado.Pilotes.Count = 0 Then Return r

        ' Peso propio opcional ─────────────────────────────────────
        Dim pesoExtra As Double = PesoEstabilizante(tipoDado, contenedor)
        Dim cg = DadoGeometria.CentroideGrupoPilotes(tipoDado.Pilotes)
        Dim ins = DadoCombinadoService.PuntoInsercion(dado, tipoDado)
        r.Excentricidad_X = ins.X - cg.X
        r.Excentricidad_Y = ins.Y - cg.Y

        ' Dos juegos (desde 2026-12-17): DISEÑO para la resistencia del pilote y el
        ' dado, SERVICIO para la capacidad admisible del suelo. Antes había una sola
        ' lista y Qc se comparaba con cargas mayoradas.
        r.PorCombinacion = Recorrer(dado, tipoDado, SeleccionCombos(contenedor, False), pesoExtra)
        r.PorCombinacionServicio = If(contenedor IsNot Nothing AndAlso contenedor.TieneFamilias(),
            Recorrer(dado, tipoDado, SeleccionCombos(contenedor, True), pesoExtra), r.PorCombinacion)

        If r.PorCombinacion.Count > 0 Then
            Dim mx = r.PorCombinacion(0), mn = r.PorCombinacion(0)
            For Each rc In r.PorCombinacion
                If rc.Pu_Max > mx.Pu_Max Then mx = rc
                If rc.Pu_Min < mn.Pu_Min Then mn = rc
            Next
            r.Pu_Max_Compresion = mx.Pu_Max : r.Combo_Gob_Compresion = mx.LoadCase
            r.Pu_Min_Traccion = mn.Pu_Min : r.Combo_Gob_Traccion = mn.LoadCase
        End If
        If r.PorCombinacionServicio.Count > 0 Then
            Dim mx = r.PorCombinacionServicio(0)
            For Each rc In r.PorCombinacionServicio
                If rc.Pu_Max > mx.Pu_Max Then mx = rc
            Next
            r.Ps_Max = mx.Pu_Max : r.Combo_Gob_Servicio = mx.LoadCase
            r.Ps_Min = r.PorCombinacionServicio.Min(Function(rc) rc.Pu_Min)
        End If

        ' Agregado por pilote: máx/mín que ve cada uno, con su combinación.
        Dim n = tipoDado.Pilotes.Count
        For i = 0 To n - 1
            Dim k = i
            Dim rp As New ResumenPilote With {
                .Indice = i,
                .Numero = i + 1,
                .X_Local = tipoDado.Pilotes(i).X_Local,
                .Y_Local = tipoDado.Pilotes(i).Y_Local,
                .NombreTipoPilote = tipoDado.Pilotes(i).NombreTipoPilote}
            If r.PorCombinacion.Count > 0 Then
                Dim mx = r.PorCombinacion(0), mn = r.PorCombinacion(0)
                For Each rc In r.PorCombinacion
                    If rc.Fuerzas(k) > mx.Fuerzas(k) Then mx = rc
                    If rc.Fuerzas(k) < mn.Fuerzas(k) Then mn = rc
                Next
                rp.Pu_Max = mx.Fuerzas(k) : rp.Combo_Max = mx.LoadCase
                rp.Pu_Min = mn.Fuerzas(k) : rp.Combo_Min = mn.LoadCase
            End If
            If r.PorCombinacionServicio.Count > 0 Then
                rp.Ps_Max = r.PorCombinacionServicio.Max(Function(rc) rc.Fuerzas(k))
                rp.Ps_Min = r.PorCombinacionServicio.Min(Function(rc) rc.Fuerzas(k))
            End If

            ' Capacidad del suelo, con el tipo de ESTE pilote. En una pila la
            ' compresión sale de punta + fricción (EvaluarPilas), no de Qc.
            Dim tpI = If(contenedor?.BuscarTipoPilote(tipoDado.Pilotes(i).NombreTipoPilote), tipoPiloteDefault)
            If tpI.Qc_Admisible > 0 AndAlso rp.Ps_Max > 0 AndAlso Not tpI.EsPila() Then
                rp.CD_Compresion = Math.Round(tpI.Qc_Admisible / rp.Ps_Max, 2)
            End If
            If rp.Ps_Min < 0 Then
                If tpI.Qt_Admisible > 0 Then
                    rp.CD_Traccion = Math.Round(tpI.Qt_Admisible / Math.Abs(rp.Ps_Min), 2)
                Else
                    rp.CD_Traccion = 0.01   ' tracción sin capacidad declarada: no cumple
                End If
            End If
            r.PorPilote.Add(rp)
        Next

        EvaluarLateral(r, tipoDado, tipoPiloteDefault, contenedor)

        ' Peor pilote, cada uno con su tipo (0 = no aplica). Antes se comparaba la
        ' carga mayor con el Qc del primer tipo del dado aunque hubiera mezcla.
        r.CD_Compresion = MinPositivo(r.PorPilote.Select(Function(x) x.CD_Compresion))
        r.CD_Traccion = MinPositivo(r.PorPilote.Select(Function(x) x.CD_Traccion))
        Return r
    End Function

    ''' <summary>Menor valor &gt; 0; 0 si no hay ninguno (sentinela "no aplica").</summary>
    Public Function MinPositivo(valores As IEnumerable(Of Double)) As Double
        Dim l = valores.Where(Function(v) v > 0).ToList()
        Return If(l.Count = 0, 0, l.Min())
    End Function

    ''' <summary>
    ''' Carga lateral en los pilotes. Cabezal rígido → la fuerza horizontal se
    ''' reparte por igual: V = V_total / n. Por pilote y combinación:
    '''   geotécnico   Qlat_Admisible / V        (si el tipo trae Qlat > 0)
    '''   estructural  φVn / V, con la axial del pilote en esa combinación
    ''' Gobierna el menor de cada uno. Momento en la cabeza por la carga lateral
    ''' (pilote empotrado en el dado): no se evalúa aquí.
    ''' </summary>
    Private Sub EvaluarLateral(r As ResultadoDado, td As TipoDado, tpDefault As TipoPilote,
                               contenedor As cPilotes)
        Dim n = td.Pilotes.Count
        If n = 0 Then Return
        Dim tipos = td.Pilotes.Select(Function(p) If(contenedor?.BuscarTipoPilote(p.NombreTipoPilote), tpDefault)).ToList()
        Dim cdGeo As New List(Of Double), cdEst As New List(Of Double)

        ' Suelo: combinaciones de servicio.
        For Each rc In r.PorCombinacionServicio
            Dim v = rc.V_Total / n
            If v < 0.01 Then Continue For
            For Each tp In tipos
                If tp.Qlat_Admisible > 0 Then cdGeo.Add(tp.Qlat_Admisible / v)
            Next
        Next
        ' Resistencia: combinaciones de diseño. La pila se revisa en EvaluarPilas.
        For Each rc In r.PorCombinacion
            Dim v = rc.V_Total / n
            If v > r.Vu_Pilote_Max Then r.Vu_Pilote_Max = v : r.Combo_Gob_Lateral = rc.LoadCase
            If v < 0.01 Then Continue For
            For i = 0 To n - 1
                If tipos(i).EsPila() OrElse tipos(i).RefuerzoPorDefinir Then Continue For
                Dim phiVn = PhiVnPilote(tipos(i), rc.Fuerzas(i))
                If phiVn > 0 Then cdEst.Add(phiVn / v)
            Next
        Next
        r.CD_Lateral = Math.Round(MinPositivo(cdGeo), 2)
        r.CD_Cortante_Pilote = Math.Round(MinPositivo(cdEst), 2)
    End Sub

    ''' <summary>
    ''' φVs del estribo circular o la espiral [kN]: 0.75·2·Ab·fy·0.8D/s, la misma
    ''' expresión de Pilas (C.11.4.7.2). 0 si el tipo no define separación.
    ''' </summary>
    Public Function PhiVsPilote(tp As TipoPilote) As Double
        If tp Is Nothing OrElse tp.Separacion_Transversal <= 0 OrElse tp.Fy <= 0 OrElse
           String.IsNullOrEmpty(tp.Barra_Transversal) Then Return 0
        Return 0.75 * 2 * Funciones_00_Varias.AreaRefuerzo(tp.Barra_Transversal) * tp.Fy *
               (0.8 * tp.Diametro) / tp.Separacion_Transversal / 1000.0
    End Function

    ''' <summary>φVn = φVc + φVs [kN]. Micropilotes: 0 = no aplica.</summary>
    Public Function PhiVnPilote(tp As TipoPilote, nu_kN As Double) As Double
        If tp Is Nothing OrElse tp.Tipo = eTipoPilote.Micropilote Then Return 0
        Return PhiVcPilote(tp, nu_kN) + PhiVsPilote(tp)
    End Function

    ''' <summary>
    ''' φVc de un pilote circular [kN], NSR-10 C.11.2 con bw = D y d = 0.8·D:
    '''   compresión  Vc = 0.17·(1 + Nu/(14·Ag))·√f'c·bw·d     (C.11.2.1.2)
    '''   tracción    Vc = 0.17·(1 + 0.29·Nu/Ag)·√f'c·bw·d ≥ 0 (C.11.2.2.3, Nu &lt; 0)
    ''' φ = 0.75. Solo concreto; el refuerzo transversal lo suma PhiVnPilote.
    ''' Micropilotes: 0 = no aplica.
    ''' Nu en kN (+ compresión).
    ''' </summary>
    Public Function PhiVcPilote(tp As TipoPilote, nu_kN As Double) As Double
        If tp Is Nothing OrElse tp.Tipo = eTipoPilote.Micropilote Then Return 0
        If tp.Diametro <= 0 OrElse tp.Fc <= 0 Then Return 0
        Dim dmm = tp.Diametro * 1000.0
        Dim ag = Math.PI * dmm * dmm / 4.0
        Dim nuN = nu_kN * 1000.0
        Dim factor = If(nuN >= 0, 1.0 + nuN / (14.0 * ag), Math.Max(0.0, 1.0 + 0.29 * nuN / ag))
        Dim vcN = 0.17 * factor * Math.Sqrt(tp.Fc) * dmm * (0.8 * dmm)
        Return 0.75 * vcN / 1000.0
    End Function

    ''' <summary>
    ''' Corre EvaluarDado para cada Dado del contenedor y escribe los resultados
    ''' agregados (geotécnicos y estructurales) en el propio Dado para que la UI
    ''' los pueda bindear. Dado sin TipoDado o sin TipoPilote resuelto queda con
    ''' resultados en cero.
    ''' </summary>
    Public Sub EvaluarTodos(contenedor As cPilotes)
        If contenedor Is Nothing Then Return

        For Each d In contenedor.Dados
            d.Pu_Pilote_Max = 0
            d.Pu_Pilote_Min = 0
            d.CD_Compresion = 0
            d.CD_Traccion = 0
            d.CD_Compresion_Estructural = 0
            d.CD_Traccion_Estructural = 0
            d.Combo_Gob_Compresion = ""
            d.Combo_Gob_Traccion = ""
            d.Vu_Pilote_Max = 0
            d.Combo_Gob_Lateral = ""
            d.CD_Lateral = 0
            d.CD_Cortante_Pilote = 0
            d.Ps_Pilote_Max = 0
            d.Ps_Pilote_Min = 0
            d.Combo_Gob_Servicio = ""
            d.MotivoPendiente = ""

            Dim td = DadoDeCalculo(d, contenedor)
            If td Is Nothing OrElse td.Pilotes.Count = 0 Then Continue For
            d.MotivoPendiente = TextoPendiente(td, contenedor)

            ' TipoPilote default: el primero que aparezca en el dado.
            Dim nombreTp = td.Pilotes.First().NombreTipoPilote
            Dim tp = contenedor.BuscarTipoPilote(nombreTp)
            If tp Is Nothing Then Continue For

            Dim r = EvaluarDado(d, td, tp, contenedor)
            d.Pu_Pilote_Max = r.Pu_Max_Compresion
            d.Pu_Pilote_Min = r.Pu_Min_Traccion
            d.Ps_Pilote_Max = r.Ps_Max
            d.Ps_Pilote_Min = r.Ps_Min
            d.Combo_Gob_Servicio = r.Combo_Gob_Servicio
            d.CD_Compresion = r.CD_Compresion
            d.CD_Traccion = r.CD_Traccion
            d.Combo_Gob_Compresion = r.Combo_Gob_Compresion
            d.Combo_Gob_Traccion = r.Combo_Gob_Traccion
            d.Vu_Pilote_Max = r.Vu_Pilote_Max
            d.Combo_Gob_Lateral = r.Combo_Gob_Lateral
            d.CD_Lateral = r.CD_Lateral
            d.CD_Cortante_Pilote = r.CD_Cortante_Pilote

            ' Chequeo estructural axial — se corre sobre los resultados per-pilote
            ' que ya calculó EvaluarDado, usando el TipoPilote de cada pilote.
            Dim rEstr = EvaluarEstructuralDado(r, td, contenedor)
            d.CD_Compresion_Estructural = rEstr.CD_Compresion_Minima
            d.CD_Traccion_Estructural = rEstr.CD_Traccion_Minima
        Next
    End Sub

    ''' <summary>
    ''' Qué le falta al apoyo para revisarlo completo ("" = nada). Con algo
    ''' pendiente el veredicto no puede ser "cumple".
    ''' </summary>
    Public Function TextoPendiente(td As TipoDado, contenedor As cPilotes) As String
        Dim l As New List(Of String)
        For Each nom In td.Pilotes.Select(Function(p) p.NombreTipoPilote).Distinct()
            Dim tp = contenedor.BuscarTipoPilote(nom)
            If tp Is Nothing Then l.Add($"el tipo de pilote '{nom}' no existe") : Continue For
            If tp.RefuerzoPorDefinir Then l.Add($"refuerzo de {tp.Nombre} por definir")
            If tp.EsPila() Then
                If Not contenedor.TieneFamilias() Then l.Add("combinaciones sin clasificar en servicio y diseño")
                If tp.Diametro <= 0 Then l.Add($"diámetro de {tp.Nombre}")
                If tp.Esf_Friccion <= 0 AndAlso (tp.EsfAdm_Estatico <= 0 OrElse tp.EsfAdm_Dinamico <= 0) Then
                    l.Add($"esfuerzos admisibles del suelo de {tp.Nombre}")
                End If
            End If
        Next
        Return String.Join(" · ", l.Distinct())
    End Function

    ''' <summary>
    ''' Revisión completa de cada PILA del apoyo con PilaService.CalcularPila, la
    ''' misma de "Calcular" en el módulo de Pilas. A cada pila le llegan:
    '''   FZ  la del cabezal rígido · M  MomentoPorPilote · V  ΣVX/n, ΣVY/n
    ''' Necesita las combinaciones clasificadas por familias. Con el refuerzo por
    ''' definir solo se conserva la revisión del suelo.
    ''' </summary>
    Public Function EvaluarPilas(d As Dado, td As TipoDado, contenedor As cPilotes) As List(Of Elemento_Pila)
        Dim l As New List(Of Elemento_Pila)
        If d Is Nothing OrElse td Is Nothing OrElse contenedor Is Nothing OrElse Not contenedor.TieneFamilias() Then Return l
        Dim n = td.Pilotes.Count
        Dim tipos = td.Pilotes.Select(Function(p) contenedor.BuscarTipoPilote(p.NombreTipoPilote)).ToList()
        If Not tipos.Any(Function(t) t IsNot Nothing AndAlso t.EsPila()) Then Return l

        Dim peso = PesoEstabilizante(td, contenedor)
        Dim usadas As New HashSet(Of String)(contenedor.Familias.Union(), StringComparer.OrdinalIgnoreCase)
        Dim reacciones As New List(Of cCombinacionPila)
        For Each cb In DadoCombinadoService.CombinacionesDelDado(d)
            If Not usadas.Contains(cb.LoadCase) Then Continue For
            Dim fz = FuerzasPilotesCombinacion(d, td, cb, peso)
            Dim m = MomentoPorPilote(d, td, cb.LoadCase, contenedor)
            Dim vx = cb.VX, vy = cb.VY
            If d.ApoyosAgrupados IsNot Nothing Then
                For Each ag In d.ApoyosAgrupados
                    Dim c2 = ag.BuscarCombinacion(cb.LoadCase)
                    If c2 IsNot Nothing Then vx += c2.VX : vy += c2.VY
                Next
            End If
            For i = 0 To n - 1
                reacciones.Add(New cCombinacionPila With {
                    .JointLabel = $"P{i + 1}", .LoadCase = cb.LoadCase, .FZ = CSng(fz(i)),
                    .MX = CSng(m(0)), .MY = CSng(m(1)), .FX = CSng(vx / n), .FY = CSng(vy / n)})
            Next
        Next

        For i = 0 To n - 1
            Dim tp = tipos(i)
            If tp Is Nothing OrElse Not tp.EsPila() OrElse tp.Diametro <= 0 Then Continue For
            Dim e As New Elemento_Pila With {
                .Name_Label = $"P{i + 1}", .Name_Elemento = tp.Nombre,
                .Df = CSng(tp.Diametro), .Dc = CSng(Math.Max(tp.DiametroCampana, tp.Diametro)), .L_Pila = CSng(tp.Longitud),
                .fc = CInt(Math.Floor(tp.Fc)), .Opcion_Hueca = "No", .N_Barra_Long = tp.Diametro_Barra_Long,
                .Acero_Long = CSng(Funciones_00_Varias.AreaRefuerzo(tp.Diametro_Barra_Long)), .Cant_Barras_Long = tp.NumBarras_Long,
                .N_Barra_Trans = tp.Barra_Transversal, .Separacion_Trans = CSng(tp.Separacion_Transversal)}
            PilaService.CalcularPila(e, reacciones, contenedor.Familias, New ParametrosCalculoPila With {
                .Fy = CSng(tp.Fy), .Espiral = tp.EsEspiral, .Recubrimiento = CSng(tp.Recubrimiento),
                .Esf_Adm_Est = CSng(tp.EsfAdm_Estatico), .Esf_Adm_Din = CSng(tp.EsfAdm_Dinamico),
                .Esf_Friccion = CSng(tp.Esf_Friccion)})
            If e.Vu <= 0 Then e.FactorShear = 0                    ' sin cortante: no aplica
            If e.Matriz_PU.Count = 0 Then
                e.Factor_Diagonal = 0 : e.Factor_CortesH = 0
            ElseIf e.Matriz_DI_PhiPn.Count > 0 AndAlso e.Factor_CortesH = 0 Then
                ' En Pilas, 0 = alguna axial fuera del diagrama (no cumple); aquí 0 es "no aplica".
                e.Factor_CortesH = 0.01F
            End If
            If tp.RefuerzoPorDefinir Then
                e.Check1_PsE = 0 : e.Check2_PsD = 0 : e.Check3_PuE = 0 : e.Check4_PuD = 0 : e.Check5_PuT = 0
                e.FactorShear = 0 : e.Factor_Diagonal = 0 : e.Factor_CortesH = 0
            End If
            l.Add(e)
        Next
        Return l
    End Function

    ''' <summary>Guarda las pilas en el apoyo y sus peores C/D.</summary>
    Public Sub AsignarPilas(d As Dado, pilas As List(Of Elemento_Pila))
        d.Pilas = pilas
        d.CD_Pila_Esfuerzos = MinPositivo(pilas.Select(Function(p) PilaService.MinChequeoEsfuerzos(p)))
        d.CD_Pila_Suelo = MinPositivo(pilas.Select(Function(p) PilaService.PeorCDSuelo(p)))
        d.CD_Pila_Cortante = MinPositivo(pilas.Select(Function(p) PilaService.PeorCDCortante(p)))
        d.CD_Pila_Flexo = MinPositivo(pilas.Select(Function(p) PilaService.PeorCDFlexo(p)))
    End Sub

    ''' <summary>
    ''' Resultado del chequeo estructural axial de un TipoPilote. Todas las
    ''' magnitudes de área en mm² y fuerzas en kN. Convención C/D habitual del
    ''' programa: 0 = "no aplica" (no se pudo evaluar o no hay demanda).
    ''' </summary>
    Public Class ResultadoEstructuralPilote
        Public Property Ag_mm2 As Double
        Public Property Ast_mm2 As Double
        Public Property CuantiaPct As Double
        Public Property PhiPn_kN As Double
        Public Property PhiTn_kN As Double
        Public Property Pu_max_kN As Double
        Public Property Pu_min_kN As Double
        ''' <summary>φPn / Pu_max. Sentinela 0 = "no aplica".</summary>
        Public Property CD_Compresion As Double
        ''' <summary>φTn / |Pu_min|. Sentinela 0 = "no aplica" (sin tracción).</summary>
        Public Property CD_Traccion As Double
        Public Property Advertencias As New List(Of String)
    End Class

    ''' <summary>
    ''' Agregado por dado: busca el chequeo estructural más crítico entre todos
    ''' los TipoPilote presentes en el dado. Un dado puede mezclar tipos (p.ej.
    ''' pilotes perimetrales + micropilotes en el centro) y el C/D que gobierna
    ''' es el peor de todos.
    ''' </summary>
    Public Class ResultadoEstructuralDado
        Public Property PorTipoPilote As New Dictionary(Of String, ResultadoEstructuralPilote)
        Public Property CD_Compresion_Minima As Double
        Public Property CD_Traccion_Minima As Double
        Public Property Advertencias As New List(Of String)
    End Class

    ''' <summary>
    ''' Chequeo estructural axial de un TipoPilote circular. Fórmulas NSR-10:
    '''
    '''   Ag  = π·D²/4         (área bruta de concreto, mm²)
    '''   Ast = N·Ab           (área total refuerzo longitudinal, mm²)
    '''   φPn = 0.80·φ·(0.85·fc·(Ag − Ast) + fy·Ast)   [C.10.3.6.2, estribos cerrados]
    '''   φTn = 0.90·fy·Ast                             [C.9.3.2.1, tracción axial]
    '''
    ''' φ = 0.65 y 0.80 con estribos; 0.75 y 0.85 con espiral. Cuantía válida: 0.01·Ag ≤ Ast ≤ 0.08·Ag
    ''' (C.10.9.1). Fuera del rango se emite advertencia pero se calcula igual.
    ''' Entradas inválidas (D≤0, fc≤0, fy≤0, N≤0) devuelven resultado con C/D=0
    ''' y advertencia descriptiva.
    '''
    ''' Para el chequeo biaxial con M en la cabeza del pilote (DI circular) ver
    ''' v1.1 — este v1 cubre el caso dominante que es compresión/tracción axial
    ''' donde el cabezal rígido ya absorbió el momento en el grupo.
    ''' </summary>
    Public Function EvaluarEstructuralPilote(tp As TipoPilote,
                                             Pu_max_kN As Double,
                                             Pu_min_kN As Double) As ResultadoEstructuralPilote
        Dim r As New ResultadoEstructuralPilote With {
            .Pu_max_kN = Pu_max_kN,
            .Pu_min_kN = Pu_min_kN
        }
        If tp Is Nothing Then
            r.Advertencias.Add("No se resolvió el TipoPilote.")
            Return r
        End If
        If tp.Diametro <= 0 Then
            r.Advertencias.Add("Diámetro del pilote en cero.")
            Return r
        End If
        If tp.Fc <= 0 OrElse tp.Fy <= 0 Then
            r.Advertencias.Add($"Falta fc o fy en el TipoPilote '{tp.Nombre}'.")
            Return r
        End If
        If tp.NumBarras_Long <= 0 OrElse String.IsNullOrEmpty(tp.Diametro_Barra_Long) Then
            r.Advertencias.Add($"Falta refuerzo longitudinal en el TipoPilote '{tp.Nombre}'.")
            Return r
        End If

        ' Áreas (mm²). Diametro está en metros.
        Dim D_mm = tp.Diametro * 1000.0
        r.Ag_mm2 = Math.PI * D_mm * D_mm / 4.0
        r.Ast_mm2 = tp.NumBarras_Long * Funciones_00_Varias.AreaRefuerzo(tp.Diametro_Barra_Long)
        r.CuantiaPct = 100.0 * r.Ast_mm2 / r.Ag_mm2

        If r.Ast_mm2 <= 0 Then
            r.Advertencias.Add("Área de refuerzo en cero — revisa diámetro de barra.")
            Return r
        End If
        If r.CuantiaPct < 1.0 Then
            r.Advertencias.Add($"Cuantía {r.CuantiaPct:0.00}% < 1% (NSR-10 C.10.9.1).")
        End If
        If r.CuantiaPct > 8.0 Then
            r.Advertencias.Add($"Cuantía {r.CuantiaPct:0.00}% > 8% (NSR-10 C.10.9.1).")
        End If

        ' φPn y φTn. fc, fy en MPa → N/mm². Pn en N → ÷1000 para kN.
        Dim phi_c = If(tp.EsEspiral, 0.75, 0.65)          ' C.9.3.2.2
        Dim factor_axial = If(tp.EsEspiral, 0.85, 0.8)    ' C.10.3.6
        Const phi_t As Double = 0.90          ' φ para tracción (C.9.3.2.1).

        Dim Pn_N = 0.85 * tp.Fc * (r.Ag_mm2 - r.Ast_mm2) + tp.Fy * r.Ast_mm2
        r.PhiPn_kN = factor_axial * phi_c * Pn_N / 1000.0

        Dim Tn_N = tp.Fy * r.Ast_mm2
        r.PhiTn_kN = phi_t * Tn_N / 1000.0

        ' C/D ───────────────────────────────────────────────────────
        If Pu_max_kN > 0 AndAlso r.PhiPn_kN > 0 Then
            r.CD_Compresion = Math.Round(r.PhiPn_kN / Pu_max_kN, 2)
        End If
        ' Tracción: sentinela 0 cuando Pu_min >= 0 (no hay demanda).
        If Pu_min_kN < 0 AndAlso r.PhiTn_kN > 0 Then
            r.CD_Traccion = Math.Round(r.PhiTn_kN / Math.Abs(Pu_min_kN), 2)
        End If

        Return r
    End Function

    ''' <summary>
    ''' Chequeo estructural agregado por dado. Para cada TipoPilote presente en
    ''' el dado se toma el peor Pu_max y el peor Pu_min del conjunto de pilotes
    ''' de ese tipo (resultado de EvaluarDado.PorPilote). El C/D mínimo entre
    ''' todos los tipos gobierna y queda en CD_Compresion_Minima / CD_Traccion_Minima.
    ''' </summary>
    Public Function EvaluarEstructuralDado(resultado As ResultadoDado,
                                           tipoDado As TipoDado,
                                           contenedor As cPilotes) As ResultadoEstructuralDado
        Dim r As New ResultadoEstructuralDado()
        If resultado Is Nothing OrElse tipoDado Is Nothing OrElse contenedor Is Nothing Then
            Return r
        End If
        If resultado.PorPilote Is Nothing OrElse resultado.PorPilote.Count = 0 Then Return r

        ' Agrupar los pilotes por NombreTipoPilote y encontrar las demandas peores.
        Dim peorComp As Double = Double.MaxValue
        Dim peorTracc As Double = Double.MaxValue    ' Sentinela: si queda MaxValue → no hay tracción.
        Dim algunoConDemanda As Boolean = False

        For Each grupo In resultado.PorPilote.GroupBy(Function(p) p.NombreTipoPilote)
            Dim tp = contenedor.BuscarTipoPilote(grupo.Key)
            If tp Is Nothing OrElse tp.RefuerzoPorDefinir OrElse tp.EsPila() Then Continue For

            Dim puMaxGrp = grupo.Max(Function(p) p.Pu_Max)
            Dim puMinGrp = grupo.Min(Function(p) p.Pu_Min)
            Dim rPilote = EvaluarEstructuralPilote(tp, puMaxGrp, puMinGrp)
            r.PorTipoPilote(grupo.Key) = rPilote

            For Each adv In rPilote.Advertencias
                r.Advertencias.Add($"[{grupo.Key}] {adv}")
            Next

            If rPilote.CD_Compresion > 0 AndAlso rPilote.CD_Compresion < peorComp Then
                peorComp = rPilote.CD_Compresion
                algunoConDemanda = True
            End If
            If rPilote.CD_Traccion > 0 AndAlso rPilote.CD_Traccion < peorTracc Then
                peorTracc = rPilote.CD_Traccion
            End If
        Next

        r.CD_Compresion_Minima = If(algunoConDemanda, peorComp, 0.0)
        r.CD_Traccion_Minima = If(peorTracc < Double.MaxValue, peorTracc, 0.0)
        Return r
    End Function

    ''' <summary>
    ''' Validación geométrica: pilotes dentro del polígono con recubrimiento y
    ''' separación mínima entre pilotes.
    ''' </summary>
    Public Function ValidarGeometria(tipoDado As TipoDado,
                                     contenedor As cPilotes) As List(Of String)
        Dim errores As New List(Of String)
        If tipoDado Is Nothing Then Return errores

        If tipoDado.Pilotes Is Nothing OrElse tipoDado.Pilotes.Count = 0 Then
            errores.Add("El dado no tiene pilotes definidos.")
            Return errores
        End If

        If tipoDado.Poligono Is Nothing OrElse tipoDado.Poligono.Count < 3 Then
            errores.Add("El polígono del dado necesita al menos 3 vértices.")
        End If

        ' Pilote dentro del polígono con holgura de recubrimiento
        For i = 0 To tipoDado.Pilotes.Count - 1
            Dim p = tipoDado.Pilotes(i)
            Dim tp = contenedor?.BuscarTipoPilote(p.NombreTipoPilote)
            Dim radioP = If(tp IsNot Nothing, tp.Diametro * 0.5, 0.15)
            ' Recubrimiento lateral: holgura entre el pilote y el borde del polígono del dado.
            Dim holguraReq = radioP + tipoDado.Recub_Lat

            Dim punto = New Punto2D(p.X_Local, p.Y_Local)
            If Not DadoGeometria.PuntoDentroPoligono(punto, tipoDado.Poligono) Then
                errores.Add($"El pilote #{i + 1} está fuera del polígono del dado.")
            Else
                Dim dBorde = DadoGeometria.DistanciaAlBordePoligono(punto, tipoDado.Poligono)
                If dBorde < holguraReq Then
                    errores.Add($"El pilote #{i + 1} queda a {dBorde * 100:0} cm del borde (se requieren {holguraReq * 100:0} cm).")
                End If
            End If
        Next

        ' Separación mínima entre pilotes (3·d del pilote mayor)
        Dim dMax As Double = 0.3
        For Each p In tipoDado.Pilotes
            Dim tp = contenedor?.BuscarTipoPilote(p.NombreTipoPilote)
            If tp IsNot Nothing AndAlso tp.Diametro > dMax Then dMax = tp.Diametro
        Next
        Dim sMin = tipoDado.FactorSeparacionMinima * dMax
        For Each par In DadoGeometria.PilotesDemasiadoCerca(tipoDado.Pilotes, sMin)
            errores.Add($"Pilotes #{par.Item1 + 1} y #{par.Item2 + 1} están a menos de {sMin * 100:0} cm (mínimo {tipoDado.FactorSeparacionMinima:0}·d).")
        Next

        Return errores
    End Function

    ''' <summary>
    ''' Genera un layout de pilotes dentro de un polígono rectangular n × m.
    ''' Útil para que la UI arranque con algo sensato. El caller sobreescribe
    ''' tipoDado.Pilotes.
    ''' </summary>
    Public Function GenerarLayoutRectangular(filas As Integer, columnas As Integer,
                                             separacion As Double, nombreTipoPilote As String) _
                                             As List(Of PilotePosicion)
        Dim lista As New List(Of PilotePosicion)
        If filas < 1 OrElse columnas < 1 Then Return lista
        Dim x0 = -(columnas - 1) * separacion * 0.5
        Dim y0 = -(filas - 1) * separacion * 0.5
        For i = 0 To filas - 1
            For j = 0 To columnas - 1
                lista.Add(New PilotePosicion(x0 + j * separacion, y0 + i * separacion, nombreTipoPilote))
            Next
        Next
        Return lista
    End Function

    ''' <summary>
    ''' Genera un layout circular de n pilotes a radio r. Útil para pilas
    ''' circulares o grupos compactos con simetría radial.
    ''' </summary>
    Public Function GenerarLayoutCircular(numPilotes As Integer, radio As Double,
                                          nombreTipoPilote As String) As List(Of PilotePosicion)
        Dim lista As New List(Of PilotePosicion)
        If numPilotes < 1 Then Return lista
        For i = 0 To numPilotes - 1
            Dim theta = 2 * Math.PI * i / numPilotes - Math.PI * 0.5
            lista.Add(New PilotePosicion(radio * Math.Cos(theta),
                                         radio * Math.Sin(theta),
                                         nombreTipoPilote))
        Next
        Return lista
    End Function

    ''' <summary>
    ''' Genera un polígono regular de n lados con radio circunscrito r, centrado
    ''' en el origen. Para hexágono/pentágono/octágono.
    ''' </summary>
    Public Function GenerarPoligonoRegular(numLados As Integer, radio As Double) As List(Of Punto2D)
        Dim lista As New List(Of Punto2D)
        If numLados < 3 Then Return lista
        For i = 0 To numLados - 1
            Dim theta = 2 * Math.PI * i / numLados - Math.PI * 0.5
            lista.Add(New Punto2D(radio * Math.Cos(theta), radio * Math.Sin(theta)))
        Next
        Return lista
    End Function

    ''' <summary>Genera un polígono rectangular centrado en el origen.</summary>
    Public Function GenerarPoligonoRectangular(ancho As Double, alto As Double) As List(Of Punto2D)
        Dim a = ancho * 0.5, b = alto * 0.5
        Return New List(Of Punto2D) From {
            New Punto2D(-a, -b),
            New Punto2D(a, -b),
            New Punto2D(a, b),
            New Punto2D(-a, b)
        }
    End Function

    ' =====================================================================
    '  Flexo-compresión biaxial del pilote
    '  Reusa AnalisisSeccionV2Service (Módulo 10) — fuente única de DI.
    ' =====================================================================

    ''' <summary>
    ''' Genera las barras longitudinales de un pilote circular como
    ''' List(Of RefuerzoSimple), listo para alimentar AnalisisSeccionV2Service.
    ''' Las barras quedan equiespaciadas en un círculo de radio
    ''' (D/2 − Recubrimiento). Coordenadas en METROS (convención del Módulo 10).
    ''' </summary>
    Public Function GenerarBarrasCirculares(tp As TipoPilote) As List(Of RefuerzoSimple)
        Dim lista As New List(Of RefuerzoSimple)
        If tp Is Nothing OrElse tp.NumBarras_Long < 2 Then Return lista
        Dim radio = (tp.Diametro * 0.5) - tp.Recubrimiento
        If radio <= 0 Then Return lista
        Dim Ab = Funciones_00_Varias.AreaRefuerzo(tp.Diametro_Barra_Long)   ' mm²
        Dim db_m = DadoChequeosService.DiametroBarraEnMm(tp.Diametro_Barra_Long) / 1000.0
        For i = 0 To tp.NumBarras_Long - 1
            Dim theta = 2 * Math.PI * i / tp.NumBarras_Long
            lista.Add(New RefuerzoSimple(
                i, tp.Diametro_Barra_Long,
                CSng(db_m), CSng(Ab),
                CSng(radio * Math.Cos(theta)),
                CSng(radio * Math.Sin(theta))))
        Next
        Return lista
    End Function

    ''' <summary>
    ''' Resultado de flexo-compresión biaxial de un pilote circular.
    ''' </summary>
    Public Class ResultadoFlexoCompPilote
        Public Property Pu_kN As Double
        Public Property Mx_kNm As Double
        Public Property My_kNm As Double
        Public Property PhiMn_kNm As Double     ' capacidad al mismo Pu (sección circular → iso)
        Public Property Bresler As Double       ' √((Mx/φMn)² + (My/φMn)²)
        Public Property CD As Double
        Public Property Convergio As Boolean
        Public Property Mensaje As String = ""
    End Class

    ''' <summary>
    ''' Chequeo biaxial de flexo-compresión usando el DI canónico del Módulo 10.
    ''' Dado un pilote circular con Pu, Mx, My, calcula Mn al axial Pu (una vez,
    ''' porque la sección circular es rotacionalmente simétrica) y aplica Bresler
    ''' elíptico: C/D = 1 / √((Mx/φMn)² + (My/φMn)²).
    ''' </summary>
    Public Function EvaluarFlexoCompresionBiaxial(tp As TipoPilote,
                                                  Pu_kN As Double,
                                                  Mx_kNm As Double,
                                                  My_kNm As Double) As ResultadoFlexoCompPilote
        Dim r As New ResultadoFlexoCompPilote With {
            .Pu_kN = Pu_kN, .Mx_kNm = Mx_kNm, .My_kNm = My_kNm
        }
        If tp Is Nothing Then r.Mensaje = "TipoPilote nulo." : Return r
        If tp.Diametro <= 0 OrElse tp.Fc <= 0 OrElse tp.Fy <= 0 Then
            r.Mensaje = "TipoPilote sin fc/fy/diámetro válidos." : Return r
        End If
        If tp.NumBarras_Long < 2 Then r.Mensaje = "Mínimo 2 barras longitudinales." : Return r

        Dim di = DiagramaInteraccionPilote(tp)
        If di Is Nothing Then r.Mensaje = "No se generaron barras." : Return r
        Return FlexoConDiagrama(di, Pu_kN, Mx_kNm, My_kNm)
    End Function

    ''' <summary>
    ''' Flexo-compresión contra un diagrama ya armado: C/D = φMn(Pu) / √(Mx² + My²).
    ''' P fuera del diagrama → 0.01 (no cumple). φ variable: hasta 2026-12-17 era
    ''' 0.65 fijo.
    ''' </summary>
    Public Function FlexoConDiagrama(di As Funciones_10_AnalisisSeccion.DatosDI10, Pu_kN As Double,
                                     Mx_kNm As Double, My_kNm As Double) As ResultadoFlexoCompPilote
        Dim r As New ResultadoFlexoCompPilote With {.Pu_kN = Pu_kN, .Mx_kNm = Mx_kNm, .My_kNm = My_kNm}
        Dim phiMn = PhiMnEnP(di, Pu_kN)
        Dim mu = Math.Sqrt(Mx_kNm * Mx_kNm + My_kNm * My_kNm)
        If phiMn < 0 Then
            r.Mensaje = "La axial queda fuera del diagrama de interacción."
            r.CD = 0.01
            Return r
        End If
        r.Convergio = True
        r.PhiMn_kNm = phiMn
        If mu <= 0.01 Then Return r
        r.Bresler = If(phiMn > 0, mu / phiMn, Double.MaxValue)
        r.CD = Math.Max(0.01, Math.Round(phiMn / mu, 2))
        Return r
    End Function

    ''' <summary>φMn [kN·m] del diagrama a la axial P (+ compresión); −1 si P queda fuera.</summary>
    Public Function PhiMnEnP(di As Funciones_10_AnalisisSeccion.DatosDI10, P As Double) As Double
        If di Is Nothing OrElse di.PhiPn.Count < 2 Then Return -1
        Dim mejor = -1.0
        For k = 0 To di.PhiPn.Count - 2
            Dim a As Double = di.PhiPn(k), b As Double = di.PhiPn(k + 1)
            If (a - P) * (b - P) > 0 Then Continue For
            Dim ma As Double = di.PhiMn(k), mb As Double = di.PhiMn(k + 1)
            Dim m = If(Math.Abs(b - a) < 0.000001, Math.Max(ma, mb), ma + (P - a) / (b - a) * (mb - ma))
            mejor = Math.Max(mejor, m)
        Next
        Return mejor
    End Function

    ''' <summary>
    ''' Diagrama de interacción nominal + mayorado del pilote circular. Envoltorio
    ''' sobre Funciones_10_AnalisisSeccion.DI_Circular10 que arma las barras a
    ''' partir del TipoPilote. Nothing si faltan datos (diam/fc/fy/barras).
    ''' Se expone para que la UI del detalle muestre SIEMPRE el DI del pilote
    ''' (diagnóstico "¿estoy trabajando por P solamente?"), incluso con dado
    ''' rígido.
    ''' </summary>
    Public Function DiagramaInteraccionPilote(tp As TipoPilote) As Funciones_10_AnalisisSeccion.DatosDI10
        If tp Is Nothing Then Return Nothing
        If tp.Diametro <= 0 OrElse tp.Fc <= 0 OrElse tp.Fy <= 0 Then Return Nothing
        If tp.NumBarras_Long < 2 Then Return Nothing
        Dim barras = GenerarBarrasCirculares(tp)
        If barras.Count = 0 Then Return Nothing
        ' La pila guarda f'c entero (Elemento_Pila.fc): el mismo valor, para que el
        ' diagrama que se dibuja sea el del veredicto.
        Dim fc = If(tp.EsPila(), Math.Floor(tp.Fc), tp.Fc)
        Return Funciones_10_AnalisisSeccion.DI_Circular10(
            CSng(tp.Diametro), barras,
            CSng(fc), CSng(tp.Fy), 200000.0F,
            0.0F, tp.EsEspiral)
    End Function

    ''' <summary>Un punto de demanda (P, M) de una combinación para un pilote dado.</summary>
    Public Class DemandaPMPilote
        Public Property Combo As String = ""
        Public Property Pu_kN As Double        ' + compresión
        Public Property Mu_kNm As Double       ' |M| resultante (biaxial)
        Public Property Mx_kNm As Double
        Public Property My_kNm As Double
        Public Property Familia As String = ""
        ''' <summary>φMn del diagrama a la axial Pu; 0 si Pu queda fuera.</summary>
        Public Property PhiMn_kNm As Double
        ''' <summary>Corte horizontal: φMn(Pu) / Mu. 0 = no aplica (sin momento).</summary>
        Public Property CD_Horizontal As Double
        ''' <summary>Recta diagonal: P y M crecen en la misma proporción.</summary>
        Public Property CD_Diagonal As Double
        ''' <summary>El menor de los dos que aplican; 0 = sin diagrama o sin demanda.</summary>
        Public Property CD As Double
    End Class

    ''' <summary>
    ''' C/D de cada demanda contra el diagrama del pilote: única definición, la usan
    ''' el veredicto (EvaluarFlexoPilotes) y la pestaña del diagrama. Mismo criterio
    ''' de Pilas: corte horizontal y recta diagonal, y decide el menor. Hasta
    ''' 2026-12-17 el pilote solo miraba el corte horizontal.
    ''' Sin momento queda la axial, φPn,max / Pu o φTn / |Pu|. Axial fuera del
    ''' diagrama o micropilote con momento → 0.01 (no cumple).
    ''' </summary>
    Public Sub CalcularCDDemandas(demandas As List(Of DemandaPMPilote), tp As TipoPilote,
                                  di As Funciones_10_AnalisisSeccion.DatosDI10)
        If demandas Is Nothing OrElse tp Is Nothing OrElse tp.RefuerzoPorDefinir Then Return
        Dim micro = tp.Tipo = eTipoPilote.Micropilote
        For Each q In demandas
            Dim conM = q.Mu_kNm > 0.01
            If di Is Nothing OrElse di.PhiPn.Count < 2 Then
                If conM Then q.CD = 0.01
                Continue For
            End If
            Dim phiMn = PhiMnEnP(di, q.Pu_kN)
            q.PhiMn_kNm = Math.Max(0, phiMn)
            If conM Then q.CD_Horizontal = If(phiMn < 0, 0.01, Math.Max(0.01, Math.Round(phiMn / q.Mu_kNm, 2)))
            If conM OrElse Math.Abs(q.Pu_kN) > 0.01 Then
                Dim dg As Double = PilaService.FDiagonal(q.Pu_kN, If(conM, q.Mu_kNm, 0), di.PhiPn, di.PhiMn)
                If Not Double.IsNaN(dg) AndAlso Not Double.IsInfinity(dg) Then q.CD_Diagonal = Math.Max(0.01, Math.Round(dg, 2))
            End If
            q.CD = If(micro AndAlso conM, 0.01, MinPositivo({q.CD_Horizontal, q.CD_Diagonal}))
        Next
    End Sub

    ''' <summary>
    ''' Demandas (Pu, |M|) por combinación de un pilote INDIVIDUAL del dado.
    ''' Pu viene del cabezal rígido para esa combinación y M de MomentoPorPilote.
    ''' </summary>
    Public Function DemandasPilote(dado As Dado, td As TipoDado, r As ResultadoDado,
                                   contenedor As cPilotes, indicePilote As Integer) As List(Of DemandaPMPilote)
        Dim lista As New List(Of DemandaPMPilote)
        If dado Is Nothing OrElse td Is Nothing OrElse r Is Nothing Then Return lista
        If td.Pilotes Is Nothing OrElse indicePilote < 0 OrElse indicePilote >= td.Pilotes.Count Then Return lista

        ' La flexo de la pila va con las de diseño (PilaService); las de tracción, en su chequeo.
        Dim tp = contenedor?.BuscarTipoPilote(td.Pilotes(indicePilote).NombreTipoPilote)
        Dim conFamilias = contenedor IsNot Nothing AndAlso contenedor.TieneFamilias()
        Dim solo As HashSet(Of String) = Nothing
        If conFamilias AndAlso tp IsNot Nothing AndAlso tp.EsPila() Then
            solo = New HashSet(Of String)(contenedor.Familias.Diseno(), StringComparer.OrdinalIgnoreCase)
        End If
        For Each rc In r.PorCombinacion
            If solo IsNot Nothing AndAlso Not solo.Contains(rc.LoadCase) Then Continue For
            Dim m = MomentoPorPilote(dado, td, rc.LoadCase, contenedor)
            Dim fam = If(Not conFamilias, "",
                If(contenedor.Familias.SismoDiseno.Contains(rc.LoadCase, StringComparer.OrdinalIgnoreCase), "Sísmica",
                If(contenedor.Familias.GravDiseno.Contains(rc.LoadCase, StringComparer.OrdinalIgnoreCase), "Gravitacional", "Tracción")))
            lista.Add(New DemandaPMPilote With {
                .Combo = rc.LoadCase, .Familia = fam, .Pu_kN = rc.Fuerzas(indicePilote),
                .Mx_kNm = m(0), .My_kNm = m(1), .Mu_kNm = Math.Sqrt(m(0) * m(0) + m(1) * m(1))})
        Next
        Return lista
    End Function

End Module
