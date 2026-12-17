Imports System.Data

''' <summary>
''' ViewModel de la ventana de detalle de un apoyo (Dado). Expone:
'''   · Datos del apoyo (joint, dado asignado, coords)
'''   · ResumenPorPilote — una fila por pilote con máx/mín y combo gobernante
'''   · Matriz combinaciones × pilotes como DataTable (columnas dinámicas)
''' La UI se enlaza directamente; el VM no tiene commands porque es puro
''' detalle de solo-lectura.
''' </summary>
Public Class DadoDetalleVM
    Inherits ObservableVM

    Public ReadOnly Modelo As Dado
    Public ReadOnly TipoDado As TipoDado
    Public ReadOnly Contenedor As cPilotes
    Public ReadOnly Resultado As PiloteService.ResultadoDado
    Public ReadOnly STM As STMService.ResultadoSTM
    ''' <summary>Dado combinado: flexión y cortante como viga entre columnas (Nothing si no aplica).</summary>
    Public ReadOnly Viga As DadoCombinadoService.ResultadoVigaCombinada
    ''' <summary>Flexión + cortante por sección en X (dado de un apoyo).</summary>
    Public ReadOnly FlexCortX As DadoChequeosService.ResultadoFlexionCortanteSeccion
    ''' <summary>Flexión + cortante por sección en Y (dado de un apoyo).</summary>
    Public ReadOnly FlexCortY As DadoChequeosService.ResultadoFlexionCortanteSeccion
    ''' <summary>Punzonamiento por pilote individual (C.15.5.4).</summary>
    Public ReadOnly PunzPilotes As DadoChequeosService.ResultadoPunzonamientoPilotes

    ''' <summary>Tabla con columnas dinámicas: Combo | P1 | P2 | ... | Pn | Pmax | Pmin.</summary>
    Public ReadOnly Property MatrizCombinaciones As DataTable

    ''' <summary>Resumen por pilote individual.</summary>
    Public ReadOnly Property ResumenPorPilote As List(Of PiloteService.ResumenPilote)

    Public Sub New(modelo As Dado, contenedor As cPilotes)
        Me.Modelo = modelo
        Me.Contenedor = contenedor
        ' Pila directa: un dado virtual de un solo pilote, sin concreto.
        Me.TipoDado = PiloteService.DadoDeCalculo(modelo, contenedor)

        Dim tpDefault As TipoPilote = Nothing
        If TipoDado IsNot Nothing AndAlso TipoDado.Pilotes.Count > 0 Then
            tpDefault = contenedor?.BuscarTipoPilote(TipoDado.Pilotes.First().NombreTipoPilote)
        End If
        _tipoPiloteDefault = tpDefault

        If TipoDado Is Nothing OrElse tpDefault Is Nothing Then
            Resultado = New PiloteService.ResultadoDado()
        Else
            Resultado = PiloteService.EvaluarDado(modelo, TipoDado, tpDefault, contenedor)
        End If
        If modelo.EsApoyoDirecto() OrElse TipoDado Is Nothing OrElse tpDefault Is Nothing Then
            STM = New STMService.ResultadoSTM()
        Else
            ' Dado combinado: se muestra el modelo de la columna que gobierna.
            Dim modelos = STMService.EvaluarPorColumna(modelo, TipoDado, Resultado, contenedor)
            STM = STMService.Gobernante(modelos)
            _nodosSuperiores = modelos.Select(Function(x) x.Modelo.Comparacion).ToList()
            If modelo.EsCombinado() Then
                Viga = DadoCombinadoService.EvaluarVigaCombinada(modelo, TipoDado, Resultado, contenedor)
            Else
                ' Dado de un apoyo: chequeos por sección en X e Y (dual al combinado).
                FlexCortX = DadoChequeosService.EvaluarFlexionCortante(modelo, TipoDado, Resultado, contenedor, "X")
                FlexCortY = DadoChequeosService.EvaluarFlexionCortante(modelo, TipoDado, Resultado, contenedor, "Y")
            End If
            PunzPilotes = DadoChequeosService.EvaluarPunzonamientoPorPilote(modelo, TipoDado, Resultado, contenedor)
        End If

        _resumenPorPilote = Resultado.PorPilote
        _matrizCombinaciones = BuildMatriz()
    End Sub

    ' ── Bindings para la pestaña STM ─────────────────────────────

    Private ReadOnly _nodosSuperiores As New List(Of ComparacionNodoSuperior)

    ''' <summary>Nodo superior con los dos criterios, una fila por columna.</summary>
    Public ReadOnly Property NodosSuperiores As List(Of ComparacionNodoSuperior)
        Get
            Return _nodosSuperiores
        End Get
    End Property

    Public ReadOnly Property Puntales As List(Of PuntalSTM)
        Get
            Return If(STM.Modelo IsNot Nothing, STM.Modelo.Puntales, New List(Of PuntalSTM))
        End Get
    End Property

    Public ReadOnly Property Tensores As List(Of TensorSTM)
        Get
            If STM.Modelo Is Nothing Then Return New List(Of TensorSTM)
            Dim todos As New List(Of TensorSTM)
            todos.AddRange(STM.Modelo.TensoresX)
            todos.AddRange(STM.Modelo.TensoresY)
            Return todos
        End Get
    End Property

    Public ReadOnly Property Nodos As List(Of NodoSTM)
        Get
            If STM.Modelo Is Nothing OrElse STM.Modelo.NodoSuperior Is Nothing Then
                Return New List(Of NodoSTM)
            End If
            Dim todos As New List(Of NodoSTM) From {STM.Modelo.NodoSuperior}
            todos.AddRange(STM.Modelo.NodosInferiores)
            Return todos
        End Get
    End Property

    Public ReadOnly Property CD_STM_Puntal As Double
        Get
            Return STM.CD_Puntal_Minimo
        End Get
    End Property

    Public ReadOnly Property CD_STM_Nodo As Double
        Get
            Return STM.CD_Nodo_Minimo
        End Get
    End Property

    Public ReadOnly Property As_STM_X As Double
        Get
            Return STM.As_X_cm2
        End Get
    End Property

    Public ReadOnly Property As_STM_Y As Double
        Get
            Return STM.As_Y_cm2
        End Get
    End Property

    Public ReadOnly Property As_STM_X_Provisto As Double
        Get
            Return STM.As_X_Provisto_cm2
        End Get
    End Property

    Public ReadOnly Property As_STM_Y_Provisto As Double
        Get
            Return STM.As_Y_Provisto_cm2
        End Get
    End Property

    Public ReadOnly Property CD_STM_Tensor_X As Double
        Get
            Return STM.CD_Tensor_X
        End Get
    End Property

    Public ReadOnly Property CD_STM_Tensor_Y As Double
        Get
            Return STM.CD_Tensor_Y
        End Get
    End Property

    Public ReadOnly Property Refuerzo_X_Resumen As String
        Get
            ' Barras paralelas al tensor X (las repartidas en Y): base + adicional.
            Dim t = If(TipoDado Is Nothing, "", TipoDado.TextoRefuerzo(False, "Y"))
            Return If(t = "", "sin refuerzo", t)
        End Get
    End Property

    Public ReadOnly Property Refuerzo_Y_Resumen As String
        Get
            ' Barras paralelas al tensor Y (las repartidas en X): base + adicional.
            Dim t = If(TipoDado Is Nothing, "", TipoDado.TextoRefuerzo(False, "X"))
            Return If(t = "", "sin refuerzo", t)
        End Get
    End Property

    Public ReadOnly Property RelacionLH As Double
        Get
            Return If(STM.Modelo IsNot Nothing, STM.Modelo.RelacionLH, 0)
        End Get
    End Property

    Public ReadOnly Property DadoEsbelto As Boolean
        Get
            Return STM.DadoEsbelto
        End Get
    End Property

    Public ReadOnly Property AdvertenciasSTM As String
        Get
            Return String.Join(Environment.NewLine, STM.Advertencias)
        End Get
    End Property

    Private Function BuildMatriz() As DataTable
        Dim dt As New DataTable()
        dt.Columns.Add("Combo", GetType(String))
        Dim n = If(TipoDado IsNot Nothing, TipoDado.Pilotes.Count, 0)
        For i = 1 To n
            dt.Columns.Add($"P{i}", GetType(Double))
        Next
        dt.Columns.Add("Pmax", GetType(Double))
        dt.Columns.Add("Pmin", GetType(Double))
        dt.Columns.Add("Gob", GetType(String))

        If Resultado Is Nothing OrElse Resultado.PorCombinacion Is Nothing Then Return dt
        For Each rc In Resultado.PorCombinacion
            Dim row = dt.NewRow()
            row("Combo") = rc.LoadCase
            Dim valores = rc.Fuerzas
            If valores IsNot Nothing Then
                For i = 0 To Math.Min(n, valores.Length) - 1
                    row($"P{i + 1}") = Math.Round(valores(i), 1)
                Next
            End If
            row("Pmax") = Math.Round(rc.Pu_Max, 1)
            row("Pmin") = Math.Round(rc.Pu_Min, 1)
            Dim marca = ""
            If rc.LoadCase = Resultado.Combo_Gob_Compresion Then marca &= "★ comp"
            If rc.LoadCase = Resultado.Combo_Gob_Traccion Then
                If marca.Length > 0 Then marca &= " · "
                marca &= "★ tracc"
            End If
            row("Gob") = marca
            dt.Rows.Add(row)
        Next
        Return dt
    End Function

    ' ── Propiedades de visualización ─────────────────────────────

    Public ReadOnly Property Titulo As String
        Get
            Return $"Detalle apoyo {Modelo.JointLabel}"
        End Get
    End Property

    Public ReadOnly Property SubtituloOrigen As String
        Get
            Return If(String.IsNullOrEmpty(Modelo.SourceType), "—", Modelo.SourceType)
        End Get
    End Property

    Public ReadOnly Property SubtituloDado As String
        Get
            If Modelo.EsApoyoDirecto() Then Return $"apoyo directo sobre la pila {Modelo.NombreTipoPila}"
            Return If(String.IsNullOrEmpty(Modelo.NombreTipoDado), "(sin dado asignado)",
                      $"dado {Modelo.NombreTipoDado}")
        End Get
    End Property

    Public ReadOnly Property SubtituloCoords As String
        Get
            Return $"({Modelo.X_Global:0.00}, {Modelo.Y_Global:0.00}, {Modelo.Z_Base:0.00}) m"
        End Get
    End Property

    Public ReadOnly Property NumPilotes As Integer
        Get
            Return If(TipoDado IsNot Nothing, TipoDado.Pilotes.Count, 0)
        End Get
    End Property

    Public ReadOnly Property NumCombinaciones As Integer
        Get
            Return If(Modelo.Combinaciones Is Nothing, 0, Modelo.Combinaciones.Count)
        End Get
    End Property

    Public ReadOnly Property Pu_Max As Double
        Get
            Return Resultado.Pu_Max_Compresion
        End Get
    End Property

    Public ReadOnly Property Pu_Min As Double
        Get
            Return Resultado.Pu_Min_Traccion
        End Get
    End Property

    Public ReadOnly Property Combo_Gob_Compresion As String
        Get
            Return Resultado.Combo_Gob_Compresion
        End Get
    End Property

    Public ReadOnly Property Combo_Gob_Traccion As String
        Get
            Return Resultado.Combo_Gob_Traccion
        End Get
    End Property

    Public ReadOnly Property CD_Compresion As Double
        Get
            Return Resultado.CD_Compresion
        End Get
    End Property

    Public ReadOnly Property CD_Traccion As Double
        Get
            Return Resultado.CD_Traccion
        End Get
    End Property

    ' ── Chequeos adicionales (Pieza 2) + rigidez / flexo-compresión (Pieza 3) ──

    Public ReadOnly Property CD_Punzonamiento As Double
        Get
            Return Modelo.CD_Punzonamiento
        End Get
    End Property

    Public ReadOnly Property CD_LD_Tensor_X As Double
        Get
            Return Modelo.CD_LD_Tensor_X
        End Get
    End Property

    Public ReadOnly Property CD_LD_Tensor_Y As Double
        Get
            Return Modelo.CD_LD_Tensor_Y
        End Get
    End Property

    Public ReadOnly Property CD_Cuantia_Minima As Double
        Get
            Return Modelo.CD_Cuantia_Minima
        End Get
    End Property

    Public ReadOnly Property Lambda_Rigidez As Double
        Get
            Return Modelo.Lambda_Rigidez
        End Get
    End Property

    Public ReadOnly Property EsRigido As Boolean
        Get
            Return Modelo.EsRigido
        End Get
    End Property

    Public ReadOnly Property Beta_M As Double
        Get
            Return Modelo.Beta_M
        End Get
    End Property

    Public ReadOnly Property CD_FlexoCompresion As Double
        Get
            Return Modelo.CD_FlexoCompresion
        End Get
    End Property

    ''' <summary>True cuando el dado es flexible (β_M > 0) — activa UI de flexo-compresión.</summary>
    Public ReadOnly Property EsDadoFlexible As Boolean
        Get
            Return Modelo.Beta_M > 0
        End Get
    End Property

    ''' <summary>Resumen textual de la rigidez para la alerta de la UI.</summary>
    Public ReadOnly Property RigidezResumen As String
        Get
            If NumPilotes = 1 Then Return "Un solo pilote: toma todo el momento del apoyo como flexión."
            If Modelo.Lambda_Rigidez <= 0 Then Return "λ no evaluado"
            If EsRigido Then
                Return $"λ = {Modelo.Lambda_Rigidez:0.00} ≥ 0.50 → dado RÍGIDO · el momento del apoyo se " &
                       "redistribuye como ΔP entre pilotes. No se chequea flexo-compresión."
            End If
            Dim pct = CInt(Math.Round(Modelo.Beta_M * 100.0))
            Return $"λ = {Modelo.Lambda_Rigidez:0.00} < 0.50 → dado FLEXIBLE · se estima que ≈ {pct}% del " &
                   "momento del apoyo se transmite como flexión a cada pilote."
        End Get
    End Property

    ' ── Carga lateral en los pilotes ────────────────────────────

    Public ReadOnly Property CD_Lateral As Double
        Get
            Return Resultado.CD_Lateral
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_Pilote As Double
        Get
            Return Resultado.CD_Cortante_Pilote
        End Get
    End Property

    Public ReadOnly Property ResumenLateral As String
        Get
            If Resultado.Vu_Pilote_Max < 0.01 Then Return "Sin fuerza horizontal en las combinaciones de diseño."
            Dim tp = If(TipoDado IsNot Nothing AndAlso TipoDado.Pilotes.Count > 0,
                        Contenedor?.BuscarTipoPilote(TipoDado.Pilotes(0).NombreTipoPilote), Nothing)
            Dim qlat = If(tp IsNot Nothing AndAlso tp.Qlat_Admisible > 0, $"Qlat = {tp.Qlat_Admisible:0} kN", "Qlat no definido (no se chequea)")
            Return $"V por pilote = {Resultado.Vu_Pilote_Max:0.0} kN ({Resultado.Combo_Gob_Lateral}) · reparto igual entre " &
                   $"{Resultado.PorPilote.Count} pilotes (cabezal rígido) · {qlat}. φVn = φVc + φVs: sección circular, bw = D, d = 0.8D, " &
                   "con la axial del pilote y el refuerzo transversal del catálogo."
        End Get
    End Property

    ' ── Pilas (revisión completa del módulo de Pilas) ───────────

    Public ReadOnly Property TienePilas As Boolean
        Get
            Return Modelo.Pilas IsNot Nothing AndAlso Modelo.Pilas.Count > 0
        End Get
    End Property

    ''' <summary>Hay un dado de concreto que revisar (falso en la pila directa).</summary>
    Public ReadOnly Property TieneDado As Boolean
        Get
            Return Not Modelo.EsApoyoDirecto()
        End Get
    End Property

    ''' <summary>Una fila por pila y chequeo, con demanda, combinaciones y C/D.</summary>
    Public ReadOnly Property FilasPilas As List(Of FilaChequeoPila)
        Get
            Return FilaChequeoPila.De(Modelo)
        End Get
    End Property

    Public ReadOnly Property TextoPendiente As String
        Get
            Return If(String.IsNullOrEmpty(Modelo.MotivoPendiente), "", "Falta para la revisión completa: " & Modelo.MotivoPendiente)
        End Get
    End Property

    Public ReadOnly Property HayPendiente As Boolean
        Get
            Return TextoPendiente <> ""
        End Get
    End Property

    ' ── Dado combinado ─────────────────────────────────────────

    Public ReadOnly Property EsCombinado As Boolean
        Get
            Return Modelo.EsCombinado()
        End Get
    End Property

    Public ReadOnly Property CD_Flexion_Combinado As Double
        Get
            Return If(Viga IsNot Nothing, Viga.CD_Flexion, 0)
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_Combinado As Double
        Get
            Return If(Viga IsNot Nothing, Viga.CD_Cortante, 0)
        End Get
    End Property

    ''' <summary>Texto de la tarjeta del dado combinado.</summary>
    Public ReadOnly Property ResumenCombinado As String
        Get
            If Viga Is Nothing Then Return ""
            Dim v = Viga
            Dim lineas As New List(Of String) From {
                $"Apoyos: {Modelo.EtiquetaApoyos()} · viga sobre el eje de las columnas más alejadas " &
                $"(L = {v.Longitud:0.00} m, b = {v.Ancho_b:0.00} m, d = {v.D_Efectivo:0.00} m, barras en {v.DireccionBarras}).",
                $"Mu+ = {v.Mu_Pos:0.0} kN·m ({If(v.Combo_Mu_Pos, "—")}) → As inf req {v.As_Req_Inf_cm2:0.00} cm² · prov {v.As_Prov_Inf_cm2:0.00} cm²",
                $"Mu− = {v.Mu_Neg:0.0} kN·m ({If(v.Combo_Mu_Neg, "—")}) → As sup req {v.As_Req_Sup_cm2:0.00} cm² · prov {v.As_Prov_Sup_cm2:0.00} cm²",
                $"Vu a d de la cara = {v.Vu:0.0} kN ({If(v.Combo_Vu, "—")}) · φVc = {v.PhiVc_kN:0.0} kN (solo concreto)",
                "Punzonamiento y STM: por columna, con los pilotes más cercanos a cada una."}
            lineas.AddRange(v.Advertencias.Select(Function(a) "⚠ " & a))
            Return String.Join(Environment.NewLine, lineas)
        End Get
    End Property

    ''' <summary>Resumen textual de los chequeos adicionales (para tooltip o header).</summary>
    Public ReadOnly Property Chequeos_Resumen As String
        Get
            Dim xs As New List(Of String)
            If Modelo.CD_Punzonamiento > 0 Then xs.Add($"Punz {Modelo.CD_Punzonamiento:0.00}")
            If Modelo.CD_Cuantia_Minima > 0 Then xs.Add($"ρmin {Modelo.CD_Cuantia_Minima:0.00}")
            If Modelo.CD_LD_Tensor_X > 0 Then xs.Add($"ldX {Modelo.CD_LD_Tensor_X:0.00}")
            If Modelo.CD_LD_Tensor_Y > 0 Then xs.Add($"ldY {Modelo.CD_LD_Tensor_Y:0.00}")
            If CD_Flexion_Combinado > 0 Then xs.Add($"Flex comb {CD_Flexion_Combinado:0.00}")
            If CD_Cortante_Combinado > 0 Then xs.Add($"V comb {CD_Cortante_Combinado:0.00}")
            If Modelo.CD_Flexion_X > 0 Then xs.Add($"Flex X {Modelo.CD_Flexion_X:0.00}")
            If Modelo.CD_Flexion_Y > 0 Then xs.Add($"Flex Y {Modelo.CD_Flexion_Y:0.00}")
            If Modelo.CD_Punz_Pilote > 0 Then xs.Add($"Punz pil {Modelo.CD_Punz_Pilote:0.00}")
            Return String.Join(" · ", xs)
        End Get
    End Property

    ' ── Flexión y cortante por sección (dado uniapoyo) ──────────────

    ''' <summary>True si el dado es de un solo apoyo (los chequeos por sección X/Y aplican).</summary>
    Public ReadOnly Property EsUniapoyo As Boolean
        Get
            Return Not Modelo.EsCombinado()
        End Get
    End Property

    Public ReadOnly Property CD_Flexion_X As Double
        Get
            Return Modelo.CD_Flexion_X
        End Get
    End Property

    Public ReadOnly Property CD_Flexion_Y As Double
        Get
            Return Modelo.CD_Flexion_Y
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_X As Double
        Get
            Return Modelo.CD_Cortante_X
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_Y As Double
        Get
            Return Modelo.CD_Cortante_Y
        End Get
    End Property

    ''' <summary>
    ''' Texto largo con el detalle de flexión y cortante por sección (dado
    ''' uniapoyo). Dos líneas por dirección: Mu, As req/prov y Vu/φVc.
    ''' </summary>
    Public ReadOnly Property ResumenFlexCortSeccion As String
        Get
            If FlexCortX Is Nothing OrElse FlexCortY Is Nothing Then Return ""
            Dim lineas As New List(Of String)
            Dim pares = {Tuple.Create("X", FlexCortX), Tuple.Create("Y", FlexCortY)}
            For Each pair In pares
                Dim dir = pair.Item1, fc = pair.Item2
                Dim tieneMu = fc.Mu_Pos > 0.01 OrElse fc.Mu_Neg > 0.01
                Dim tieneVu = fc.Vu > 0.01
                If Not (tieneMu OrElse tieneVu) Then Continue For
                Dim l1 As String
                If fc.Mu_Pos > 0.01 Then
                    l1 = $"{dir}: Mu+ {fc.Mu_Pos:0.0} kN·m ({If(fc.Combo_Mu_Pos, "—")}) · " &
                         $"As_inf req {fc.As_Req_Inf_cm2:0.0} / prov {fc.As_Prov_Inf_cm2:0.0} cm²"
                Else
                    l1 = $"{dir}: sin Mu+ (acero inferior no demandado)"
                End If
                If fc.Mu_Neg > 0.01 Then
                    l1 &= $" · Mu− {fc.Mu_Neg:0.0} kN·m · As_sup req {fc.As_Req_Sup_cm2:0.0} / prov {fc.As_Prov_Sup_cm2:0.0} cm²"
                End If
                lineas.Add(l1)
                If tieneVu Then
                    lineas.Add($"{dir}: Vu {fc.Vu:0.0} kN ({If(fc.Combo_Vu, "—")}) · φVc {fc.PhiVc_kN:0.0} kN " &
                               $"(b = {fc.Ancho_b:0.00} m, d = {fc.D_Efectivo:0.00} m)")
                Else
                    lineas.Add($"{dir}: cortante no aplica (pilotes dentro de la sección crítica — lo cubre STM)")
                End If
            Next
            Return String.Join(Environment.NewLine, lineas)
        End Get
    End Property

    ' ── Punzonamiento por pilote (C.15.5.4) ─────────────────────────

    Public ReadOnly Property CD_Punz_Pilote As Double
        Get
            Return Modelo.CD_Punz_Pilote
        End Get
    End Property

    ''' <summary>"P3" si hay pilote crítico, vacío si no aplica.</summary>
    Public ReadOnly Property Pilote_Critico_Punz As String
        Get
            Return If(Modelo.Pilote_Critico_Punz > 0, $"P{Modelo.Pilote_Critico_Punz}", "")
        End Get
    End Property

    ''' <summary>Tabla para la grilla de punzonamiento por pilote (una fila por pilote).</summary>
    Public ReadOnly Property PunzFilas As List(Of DadoChequeosService.ResultadoPunzonamientoPilote)
        Get
            Return If(PunzPilotes IsNot Nothing, PunzPilotes.PorPilote, New List(Of DadoChequeosService.ResultadoPunzonamientoPilote))
        End Get
    End Property

    ''' <summary>Resumen textual del chequeo de punzonamiento por pilote.</summary>
    Public ReadOnly Property ResumenPunzPilote As String
        Get
            If PunzPilotes Is Nothing OrElse PunzPilotes.PorPilote.Count = 0 Then Return ""
            Dim conChequeo = PunzPilotes.PorPilote.Where(Function(p) p.CD > 0).Count()
            Dim sinChequeo = PunzPilotes.PorPilote.Count - conChequeo
            If conChequeo = 0 Then
                Return "Todos los pilotes quedan cubiertos por el STM (perímetro crítico solapa con la columna)."
            End If
            Dim txt = $"{conChequeo} pilote(s) con punzonamiento independiente"
            If sinChequeo > 0 Then txt &= $" · {sinChequeo} cubierto(s) por STM"
            If Not String.IsNullOrEmpty(Pilote_Critico_Punz) Then
                txt &= $" · gobierna {Pilote_Critico_Punz} (C/D {CD_Punz_Pilote:0.00})"
            End If
            Return txt
        End Get
    End Property

    ' ── Diagrama de interacción del pilote (siempre visible, diagnóstico) ──
    ' Reutiliza Funciones_10_AnalisisSeccion.DI_Circular10 vía envoltorio en
    ' PiloteService. Las demandas de cada combinación (Pu, |M| biaxial) se
    ' evalúan contra el DI para ver a simple vista si el pilote trabaja por P
    ' solo (dado rígido) o si recibe momento residual (dado flexible).

    Private ReadOnly _tipoPiloteDefault As TipoPilote
    Private _indicePiloteDI As Integer = -1

    ''' <summary>TipoPilote del pilote mostrado en el DI.</summary>
    Public ReadOnly Property TipoPiloteDI As TipoPilote
        Get
            Return If(TipoPiloteDelIndice(IndicePiloteDI), _tipoPiloteDefault)
        End Get
    End Property

    Private Function TipoPiloteDelIndice(idx As Integer) As TipoPilote
        If TipoDado Is Nothing OrElse Contenedor Is Nothing Then Return Nothing
        If idx < 0 OrElse idx >= TipoDado.Pilotes.Count Then Return Nothing
        Return Contenedor.BuscarTipoPilote(TipoDado.Pilotes(idx).NombreTipoPilote)
    End Function

    ''' <summary>
    ''' Pilote cuyo DI y demandas se muestran. Por defecto, el de menor C/D de
    ''' flexo-compresión (antes, el más cargado, que no siempre gobierna).
    ''' </summary>
    Public Property IndicePiloteDI As Integer
        Get
            If _indicePiloteDI < 0 AndAlso ResumenPorPilote IsNot Nothing AndAlso ResumenPorPilote.Count > 0 Then
                _indicePiloteDI = Enumerable.Range(0, ResumenPorPilote.Count).
                    OrderBy(Function(i) If(CDMinimo(i) > 0, CDMinimo(i), Double.MaxValue)).
                    ThenByDescending(Function(i) ResumenPorPilote(i).Pu_Max).First()
            End If
            Return Math.Max(0, _indicePiloteDI)
        End Get
        Set(value As Integer)
            If value < 0 OrElse value = _indicePiloteDI Then Return
            _indicePiloteDI = value
            _demandaSeleccionada = Nothing
            For Each n In {NameOf(IndicePiloteDI), NameOf(TipoPiloteDI), NameOf(DIPilote), NameOf(DemandasDI),
                           NameOf(DemandaSeleccionada), NameOf(TextoSeleccionDI), NameOf(DIEncabezado), NameOf(DIDiagnostico),
                           NameOf(DI_CDMinimo), NameOf(DI_Gobierna), NameOf(DI_NoCumplen), NameOf(DI_Resistencias),
                           NameOf(DI_Momentos), NameOf(DI_Refuerzo)}
                OnPropertyChanged(n)
            Next
        End Set
    End Property

    ''' <summary>Lista de pilotes seleccionables para el combo (número, tipo, C/D).</summary>
    Public ReadOnly Property PilotesSeleccionables As List(Of PiloteSeleccionableItem)
        Get
            Dim lista As New List(Of PiloteSeleccionableItem)
            If ResumenPorPilote Is Nothing Then Return lista
            For i = 0 To ResumenPorPilote.Count - 1
                Dim rp = ResumenPorPilote(i)
                Dim cd = CDMinimo(i)
                lista.Add(New PiloteSeleccionableItem With {
                    .Indice = i,
                    .Etiqueta = $"P{rp.Numero} · {rp.NombreTipoPilote} · Pu máx {rp.Pu_Max:0} kN" & If(cd > 0, $" · C/D {cd:0.00}", "")
                })
            Next
            Return lista
        End Get
    End Property

    ''' <summary>Diagrama de interacción del pilote circular (Nothing si falta info).</summary>
    Public ReadOnly Property DIPilote As Funciones_10_AnalisisSeccion.DatosDI10
        Get
            Return DIDelTipo(TipoPiloteDI)
        End Get
    End Property

    Private ReadOnly _di As New Dictionary(Of TipoPilote, Funciones_10_AnalisisSeccion.DatosDI10)

    Private Function DIDelTipo(tp As TipoPilote) As Funciones_10_AnalisisSeccion.DatosDI10
        If tp Is Nothing OrElse tp.RefuerzoPorDefinir Then Return Nothing
        If Not _di.ContainsKey(tp) Then _di(tp) = PiloteService.DiagramaInteraccionPilote(tp)
        Return _di(tp)
    End Function

    Private ReadOnly _demandas As New Dictionary(Of Integer, List(Of PiloteService.DemandaPMPilote))

    Private Function DemandasDe(i As Integer) As List(Of PiloteService.DemandaPMPilote)
        If Not _demandas.ContainsKey(i) Then
            Dim l = PiloteService.DemandasPilote(Modelo, TipoDado, Resultado, Contenedor, i)
            Dim tp = If(TipoPiloteDelIndice(i), _tipoPiloteDefault)
            PiloteService.CalcularCDDemandas(l, tp, DIDelTipo(tp))
            ' Primero la que gobierna; las que no aplican, al final.
            _demandas(i) = l.OrderBy(Function(q) If(q.CD > 0, q.CD, Double.MaxValue)).ThenByDescending(Function(q) q.Mu_kNm).ToList()
        End If
        Return _demandas(i)
    End Function

    Private Function CDMinimo(i As Integer) As Double
        Return PiloteService.MinPositivo(DemandasDe(i).Select(Function(q) q.CD))
    End Function

    ''' <summary>Cada combinación del pilote elegido con su C/D, de menor a mayor.</summary>
    Public ReadOnly Property DemandasDI As List(Of PiloteService.DemandaPMPilote)
        Get
            Return DemandasDe(IndicePiloteDI)
        End Get
    End Property

    Private _demandaSeleccionada As PiloteService.DemandaPMPilote

    ''' <summary>Combinación resaltada en la gráfica y la tabla; por defecto la que gobierna.</summary>
    Public Property DemandaSeleccionada As PiloteService.DemandaPMPilote
        Get
            If _demandaSeleccionada Is Nothing Then _demandaSeleccionada = DemandasDI.FirstOrDefault()
            Return _demandaSeleccionada
        End Get
        Set(value As PiloteService.DemandaPMPilote)
            If value Is Nothing OrElse value Is _demandaSeleccionada Then Return
            _demandaSeleccionada = value
            OnPropertyChanged()
            OnPropertyChanged(NameOf(TextoSeleccionDI))
        End Set
    End Property

    ''' <summary>De dónde sale el C/D de la combinación resaltada.</summary>
    Public ReadOnly Property TextoSeleccionDI As String
        Get
            Dim q = DemandaSeleccionada
            If q Is Nothing Then Return "Sin combinaciones de diseño."
            Dim t = $"{q.Combo}:  Pu = {q.Pu_kN:#,0} kN · Mu = {q.Mu_kNm:#,0.0} kN·m"
            If q.CD <= 0 Then Return t
            If q.Mu_kNm <= 0.01 Then Return t & $"  →  sin momento, solo axial: C/D = {q.CD:0.00}"
            If TipoPiloteDI.Tipo = eTipoPilote.Micropilote Then Return t & "  →  el micropilote no debe tomar momento: no cumple"
            If q.CD_Horizontal <= 0.01 Then Return t & $"  →  fuera de la capacidad del diagrama · recta diagonal {q.CD_Diagonal:0.00}"
            Return t & $"  →  φMn a esa axial = {q.PhiMn_kNm:#,0} kN·m · corte horizontal {q.CD_Horizontal:0.00} · " &
                   $"recta diagonal {q.CD_Diagonal:0.00} · C/D = {q.CD:0.00}"
        End Get
    End Property

    Public ReadOnly Property DI_CDMinimo As Double
        Get
            Return CDMinimo(IndicePiloteDI)
        End Get
    End Property

    Public ReadOnly Property DI_Gobierna As String
        Get
            Return If(DI_CDMinimo > 0, DemandasDI.First().Combo, "—")
        End Get
    End Property

    Public ReadOnly Property DI_NoCumplen As String
        Get
            Dim l = DemandasDI.Where(Function(q) q.CD > 0).ToList()
            If l.Count = 0 Then Return "—"
            Return $"{l.Where(Function(q) q.CD < PiloteService.UMBRAL_CD).Count()} de {l.Count}"
        End Get
    End Property

    Public ReadOnly Property DI_Resistencias As String
        Get
            Dim di = DIPilote
            Return If(di Is Nothing, "—", $"{di.PhiP0:#,0} / {Math.Abs(di.PhiPmin):#,0} kN")
        End Get
    End Property

    Public ReadOnly Property DI_Momentos As String
        Get
            Dim di = DIPilote
            Return If(di Is Nothing, "—", $"{Math.Max(0, PiloteService.PhiMnEnP(di, 0)):#,0} / {di.PhiMn.Max():#,0} kN·m")
        End Get
    End Property

    Public ReadOnly Property DI_Refuerzo As String
        Get
            Dim tp = TipoPiloteDI
            If tp Is Nothing OrElse tp.RefuerzoPorDefinir Then Return "Por definir"
            Return $"{tp.NumBarras_Long}{tp.Diametro_Barra_Long} · ρ {tp.CuantiaPct():0.00} %"
        End Get
    End Property

    ''' <summary>Encabezado textual sobre el DI con el número del pilote y su tipo.</summary>
    Public ReadOnly Property DIEncabezado As String
        Get
            Dim tp = TipoPiloteDI
            If tp Is Nothing Then Return "DI no disponible (falta TipoPilote con fc/fy/barras)."
            Dim num = IndicePiloteDI + 1
            Dim rp As PiloteService.ResumenPilote = Nothing
            If num - 1 < ResumenPorPilote.Count Then rp = ResumenPorPilote(num - 1)
            Dim pMax = If(rp IsNot Nothing, $"Pu máx = {rp.Pu_Max:0} kN", "")
            If tp.RefuerzoPorDefinir Then
                Return $"Pilote P{num} · {tp.Nombre} · refuerzo por definir. Complétalo en Pilotes → Materiales y refuerzo."
            End If
            Return $"P{num} · {tp.Nombre} · Ø{tp.Diametro:0.00} m · f'c {tp.Fc:0.#} MPa · fy {tp.Fy:0} MPa · " &
                   $"recubrimiento {tp.Recubrimiento * 100:0.#} cm al centro · {If(tp.EsEspiral, "espiral", "estribos cerrados")} · {pMax}"
        End Get
    End Property

    ''' <summary>Mensaje sobre si el dado trabaja por P o también flexiona.</summary>
    Public ReadOnly Property DIDiagnostico As String
        Get
            If NumPilotes = 1 Then
                Return "Un solo pilote: toma la axial y todo el momento del apoyo en cada combinación."
            End If
            If Modelo.Beta_M <= 0 Then
                Return "Dado rígido (λ ≥ 0.50): al pilote no le llega momento y los puntos caen " &
                       "sobre el eje P. El C/D es solo axial: φPn,max / Pu (o φTn / |Pu| en tracción)."
            End If
            Dim pct = CInt(Math.Round(Modelo.Beta_M * 100.0))
            Return $"Dado flexible (λ = {Modelo.Lambda_Rigidez:0.00}): se estima que ≈ {pct}% del momento " &
                   "del apoyo llega como flexión a cada pilote. Los puntos se separan del eje P."
        End Get
    End Property

End Class

''' <summary>
''' Un chequeo de una pila para el detalle y el Excel. Demanda y capacidad en la
''' unidad que dice el texto; CD = 0 es "no aplica".
''' </summary>
Public Class FilaChequeoPila
    Public Property Pila As String = ""
    Public Property Chequeo As String = ""
    Public Property Combinaciones As String = ""
    Public Property Demanda As Double
    Public Property Unidad As String = "kN"
    Public Property CD As Double
    Public ReadOnly Property Estado As String
        Get
            If CD <= 0 Then Return "—"
            Return If(CD >= PiloteService.UMBRAL_CD, "Cumple", "No cumple")
        End Get
    End Property

    Public Shared Function De(d As Dado) As List(Of FilaChequeoPila)
        Dim l As New List(Of FilaChequeoPila)
        If d Is Nothing OrElse d.Pilas Is Nothing Then Return l
        For Each p In d.Pilas
            Dim nombre = $"{p.Name_Label} · {p.Name_Elemento}"
            Dim f = Sub(chequeo As String, combos As String, demanda As Double, unidad As String, cd As Double)
                        l.Add(New FilaChequeoPila With {.Pila = nombre, .Chequeo = chequeo, .Combinaciones = combos,
                              .Demanda = demanda, .Unidad = unidad, .CD = Math.Round(cd, 2)})
                    End Sub
            f("Concreto 0.25·f'c·Ag", "Gravitacional de servicio", p.Ps_Estatica, "kN", p.Check1_PsE)
            f("Concreto 0.33·f'c·Ag", "Sísmica de servicio", p.Ps_Dinamica, "kN", p.Check2_PsD)
            f("Concreto 0.35·f'c·Ag", "Gravitacional de diseño", p.Pu_Estatica, "kN", p.Check3_PuE)
            f("Concreto 0.35·f'c·Ag", "Sísmica de diseño", p.Pu_Dinamica, "kN", p.Check4_PuD)
            f("Tracción φ·fy·As", "Tracción", Math.Min(0, p.P_Traccion), "kN", p.Check5_PuT)
            f("Suelo estático (punta + fricción)", "Gravitacional de servicio", p.Ps_Estatica, "kN", p.Relacion_EsfE)
            f("Suelo dinámico (punta + fricción)", "Sísmica de servicio", p.Ps_Dinamica, "kN", p.Relacion_EsfD)
            f("Cortante φVn / Vu", "Diseño", p.Vu, "kN", p.FactorShear)
            Dim mMax = If(p.Matriz_MU IsNot Nothing AndAlso p.Matriz_MU.Count > 0, CDbl(p.Matriz_MU.Max()), 0.0)
            f("Flexo-compresión: recta diagonal", If(p.Combinacion_Factor_Diagonal, "Diseño"), mMax, "kN·m", p.F_Diagonal_Efectivo)
            f("Flexo-compresión: corte horizontal", If(p.combinacion_Factor_CortesH, "Diseño"), mMax, "kN·m", p.F_CortesH_Efectivo)
        Next
        Return l
    End Function
End Class

''' <summary>Fila del combo "Pilote para el DI" del detalle (plano, de solo lectura).</summary>
Public Class PiloteSeleccionableItem
    Public Property Indice As Integer
    Public Property Etiqueta As String = ""
    Public Overrides Function ToString() As String
        Return Etiqueta
    End Function
End Class
