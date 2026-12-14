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

    ''' <summary>Tabla con columnas dinámicas: Combo | P1 | P2 | ... | Pn | Pmax | Pmin.</summary>
    Public ReadOnly Property MatrizCombinaciones As DataTable

    ''' <summary>Resumen por pilote individual.</summary>
    Public ReadOnly Property ResumenPorPilote As List(Of PiloteService.ResumenPilote)

    Public Sub New(modelo As Dado, contenedor As cPilotes)
        Me.Modelo = modelo
        Me.Contenedor = contenedor
        Me.TipoDado = contenedor?.BuscarTipoDado(modelo.NombreTipoDado)

        Dim tpDefault As TipoPilote = Nothing
        If TipoDado IsNot Nothing AndAlso TipoDado.Pilotes.Count > 0 Then
            tpDefault = contenedor?.BuscarTipoPilote(TipoDado.Pilotes.First().NombreTipoPilote)
        End If

        If TipoDado Is Nothing OrElse tpDefault Is Nothing Then
            Resultado = New PiloteService.ResultadoDado()
            STM = New STMService.ResultadoSTM()
        Else
            Resultado = PiloteService.EvaluarDado(modelo, TipoDado, tpDefault, contenedor)
            ' Dado combinado: se muestra el modelo de la columna que gobierna.
            STM = STMService.Gobernante(STMService.EvaluarPorColumna(modelo, TipoDado, Resultado, contenedor))
            If modelo.EsCombinado() Then
                Viga = DadoCombinadoService.EvaluarVigaCombinada(modelo, TipoDado, Resultado, contenedor)
            End If
        End If

        _resumenPorPilote = Resultado.PorPilote
        _matrizCombinaciones = BuildMatriz()
    End Sub

    ' ── Bindings para la pestaña STM ─────────────────────────────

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
            If TipoDado Is Nothing OrElse TipoDado.NumBarras_Inf_X <= 0 Then Return "sin refuerzo"
            Return $"{TipoDado.NumBarras_Inf_X} × {TipoDado.Diametro_Barras_Inf_X}"
        End Get
    End Property

    Public ReadOnly Property Refuerzo_Y_Resumen As String
        Get
            If TipoDado Is Nothing OrElse TipoDado.NumBarras_Inf_Y <= 0 Then Return "sin refuerzo"
            Return $"{TipoDado.NumBarras_Inf_Y} × {TipoDado.Diametro_Barras_Inf_Y}"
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
                   $"{Resultado.PorPilote.Count} pilotes (cabezal rígido) · {qlat}. φVc: sección circular, bw = D, d = 0.8D, " &
                   "con la axial del pilote; solo concreto."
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
            Return String.Join(" · ", xs)
        End Get
    End Property

End Class
