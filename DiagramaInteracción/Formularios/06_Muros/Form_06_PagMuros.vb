Imports System.IO
Imports Func_Muros = ARCO.MuroService
'Imports System.Windows.Media

Public Class Form_06_PagMuros

    Public Shared proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto
    Public Shared Muro As New Muro

    Private Rectangulos As New List(Of Rectangulo)
    Private MaxCoorX As Single = 0
    Private MinCoorX As Single = 0
    Private MaxCoorY As Single = 0
    Private MinCoorY As Single = 0


    Public Class Rectangulo
        Public Property Name As String
        Public Property Direccion As eNumeradores.eDireccion
        Public Property Tipo_M As eNumeradores.eTipoMuro
        Public Property CoorX As Single
        Public Property CoorY As Single
        Public Property Largo As Single
        Public Property Espesor As Single
    End Class

    Private Sub Button2_Click(sender As Object, e As EventArgs) Handles Button2.Click

        ' Button2 (Ejecutar) PUEBLA Lista_Muros desde las DataGridView de las hojas
        ' ETABS importadas, así que el chequeo previo es "hay hojas", no "hay muros".
        If Not PreflightValidador.HayHojasEtabsMuros(proyecto) Then Return

        Me.Cursor = Cursors.WaitCursor

        Try
        Dim Tabla As DataGridView
        Dim Col_Diseno = ColumnaService.ColumnasDiseno("Pier")
        Dim Col_Secciones = ColumnaService.ColumnasSecciones("Pier")
        Dim Col_Fuerzas = ColumnaService.ColumnasFuerzas("Pier")

        If proyecto.Elementos.Muros.Info_Diseño = True Then
            Tabla = Tabla_Diseño_Flexo

            Dim Col_Piso As Integer = 0
            Dim Col_Label As Integer = 1
            Dim Col_Seccion As Integer = 1
            Dim Salto As Integer = 2
            Dim Col_As_Req As Integer = 9
            Dim Col_Ash_Req As Integer = 15
            Dim Col_Esf_I As Integer = 16
            Dim Col_Esf_D As Integer = 17
            Dim Col_C_I As Integer = 20
            Dim Col_C_D As Integer = 22
            Dim Col_LEB_I As Integer = 24
            Dim Col_LEB_D As Integer = 25

            For i = 0 To 25
                Dim C As String = Tabla.Rows(0).Cells(i).Value.ToString
                If C.Contains("Required") Then
                    Col_As_Req = i
                End If
                If C.Contains("Shear Rebar") Then
                    Col_Ash_Req = i
                    Col_Esf_I = i + 1
                    Col_Esf_D = i + 2
                    Col_C_I = i + 5
                    Col_C_D = i + 7
                    Col_LEB_I = i + 9
                    Col_LEB_D = i + 10
                End If
            Next

            ' ── Detectar formato E17 / E23 desde la fila de unidades (DGV row 1) ──
            ' E23: esfuerzos en kN/m²  →  dividir /1000 para obtener MPa
            ' E23: Shear Rebar en m²/m →  multiplicar ×1.000.000 para obtener mm²/m
            Dim esFormatoE23_Diseno As Boolean = False
            If Tabla.Rows.Count > 1 AndAlso Tabla.Rows(1).Cells(Col_Esf_I).Value IsNot Nothing Then
                Dim unidadEsf = Tabla.Rows(1).Cells(Col_Esf_I).Value.ToString().ToLower()
                If unidadEsf.Contains("kn") OrElse unidadEsf.Contains("kpa") Then
                    esFormatoE23_Diseno = True
                End If
            End If
            Dim factorEsf As Single = If(esFormatoE23_Diseno, 0.001F, 1.0F)
            Dim factorAsh As Single = If(esFormatoE23_Diseno, 1000000.0F, 1.0F)

            Dim Lista(2, 6) As Single

            For i = 2 To Tabla.Rows.Count() - 1 Step Salto
                If Tabla.Rows(i).Cells(0).Value <> String.Empty Then

                    For j = 0 To 5
                        If IsDBNull(Tabla.Rows(i).Cells(Col_C_I + j).Value) Or IsNothing(Tabla.Rows(i).Cells(Col_C_I + j).Value) Then
                            Lista(1, j) = 0
                        Else
                            Lista(1, j) = Tabla.Rows(i).Cells(Col_C_I + j).Value
                        End If
                        If IsDBNull(Tabla.Rows(i + 1).Cells(Col_C_I + j).Value) Or IsNothing(Tabla.Rows(i + 1).Cells(Col_C_I + j).Value) Then
                            Lista(2, j) = 0
                        Else
                            Lista(2, j) = Tabla.Rows(i + 1).Cells(Col_C_I + j).Value
                        End If
                    Next

                    Dim Seccion As New SeccionMuro
                    With Seccion
                        .Name = Tabla.Rows(i).Cells(Col_Label).Value
                        .Piso = Tabla.Rows(i).Cells(Col_Piso).Value
                        .Seccion = Tabla.Rows(i).Cells(Col_Seccion).Value

                        .Cuantia_Top_Req = Convert.ToSingle(Tabla.Rows(i).Cells(Col_As_Req).Value)
                        .Cuantia_Bot_Req = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_As_Req).Value)

                        ' Shear Rebar: E17=mm²/m, E23=m²/m → normalizar a mm²/m
                        .AsH_Req_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Ash_Req).Value) * factorAsh
                        .AsH_Req_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Ash_Req).Value) * factorAsh

                        ' Esfuerzos: E17=MPa, E23=kN/m² → normalizar a MPa
                        .Esf_I_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Esf_I).Value) * factorEsf
                        .Esf_I_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Esf_I).Value) * factorEsf
                        .Esf_D_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Esf_D).Value) * factorEsf
                        .Esf_D_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Esf_D).Value) * factorEsf

                        ' C Depth: ambas versiones en metros
                        .C_I_Top = Convert.ToSingle(Lista(1, 0))
                        .C_I_Bot = Convert.ToSingle(Lista(2, 0))
                        .C_D_Top = Convert.ToSingle(Lista(1, 2))
                        .C_D_Bot = Convert.ToSingle(Lista(2, 2))
                    End With

                    Muro.Lista_Secciones.Add(Seccion)

                End If
            Next

            For i = 0 To Muro.Lista_Secciones.Count - 1
                Dim Muro_ As New Muro
                Muro_.Name = Muro.Lista_Secciones(i).Name
                Muro_.Label = Muro.Lista_Secciones(i).Name
                Muro_.Lista_Secciones = Muro.Lista_Secciones.FindAll(Function(p) p.Name = Muro_.Name)

                If proyecto.Elementos.Muros.Lista_Muros.Exists(Function(p) p.Name = Muro_.Name) Then
                Else
                    proyecto.Elementos.Muros.Lista_Muros.Add(Muro_)
                    Combo_Elementos.Items.Add(Muro_.Name)
                End If
            Next

            Check_Design.Checked = True

        End If

        If proyecto.Elementos.Muros.Info_Secciones = True Then
            Tabla = Tabla_secciones

            Dim Col_Piso As Integer = Col_Secciones(0)
            Dim Col_Name As Integer = Col_Secciones(1)
            Dim Col_Material As Integer = Col_Secciones(2)
            Dim Col_B As Integer = Col_Secciones(3)
            Dim Col_H As Integer = Col_Secciones(4)

            If proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
                For i = 2 To Tabla.Rows.Count() - 1
                    Dim Seccion As New SeccionMuro
                    Seccion.Name = Tabla.Rows(i).Cells(Col_Name).Value
                    Seccion.Piso = Tabla.Rows(i).Cells(Col_Piso).Value

                    Muro.Lista_Secciones.Add(Seccion)
                Next

                For i = 0 To Muro.Lista_Secciones.Count - 1
                    'Dim Seccion = Muro.Lista_Secciones(i)
                    Dim Muro_ As New Muro
                    Muro_.Name = Muro.Lista_Secciones(i).Name
                    Muro_.Label = Muro.Lista_Secciones(i).Name
                    Muro_.Lista_Secciones = Muro.Lista_Secciones.FindAll(Function(p) p.Name = Muro_.Name)

                    If proyecto.Elementos.Muros.Lista_Muros.Exists(Function(p) p.Name = Muro_.Name) Then
                    Else
                        If Muro_ IsNot Nothing AndAlso Not String.IsNullOrEmpty(Muro_.Name) Then
                            proyecto.Elementos.Muros.Lista_Muros.Add(Muro_)
                            Combo_Elementos.Items.Add(Muro_.Name)
                        End If

                    End If

                Next

            End If

            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros(i).Name

                For Np = 0 To proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1
                    Dim Name As String = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Name
                    Dim Piso As String = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Piso

                    Dim rowIndex As Integer = Tabla.Rows.Cast(Of DataGridViewRow)().ToList().FindIndex(Function(row) If(row.Cells(0).Value?.ToString() = Piso AndAlso
                            row.Cells(1).Value?.ToString() = Name, True, False))

                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model = Math.Min(Convert.ToSingle(Tabla.Rows(rowIndex).Cells(Col_B).Value), Convert.ToSingle(Tabla.Rows(rowIndex).Cells(Col_H).Value))
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model = Math.Max(Convert.ToSingle(Tabla.Rows(rowIndex).Cells(Col_B).Value), Convert.ToSingle(Tabla.Rows(rowIndex).Cells(Col_H).Value))
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Planos = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Planos = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).fc = Convert.ToSingle(Mid(Tabla.Rows(rowIndex).Cells(Col_Material).Value, 1, 2))

                    ' Cells(2) = AxisAngle (eje local 1, a lo largo del muro). Antes:
                    ' "> 10 → Y", que marcaba como Y un muro a 180°. La dirección
                    ' decide qué combinaciones entran a c (C.21.9.6.2).
                    Dim anguloMuro = Convert.ToDouble(Tabla.Rows(rowIndex).Cells(2).Value)
                    Dim dirMuro = MuroCombinacionesCService.DireccionPorAngulo(anguloMuro)
                    proyecto.Elementos.Muros.Lista_Muros(i).AxisAngle = anguloMuro
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Direccion_Muro = dirMuro
                    proyecto.Elementos.Muros.Lista_Muros(i).Direccion = dirMuro

                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Altura = Convert.ToSingle(Tabla.Rows(rowIndex).Cells(15).Value)
                    proyecto.Elementos.Muros.Lista_Muros(i).Coor_X = Convert.ToSingle(Tabla.Rows(rowIndex).Cells(10).Value)
                    proyecto.Elementos.Muros.Lista_Muros(i).Coor_Y = Convert.ToSingle(Tabla.Rows(rowIndex).Cells(11).Value)
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Coor_Z_Bot = Convert.ToSingle(Tabla.Rows(rowIndex).Cells(12).Value)
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Coor_Z_Top = Convert.ToSingle(Tabla.Rows(rowIndex).Cells(15).Value)

                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).As_Top_Req = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Cuantia_Top_Req * 10000
                    proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).As_Bot_Req = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Cuantia_Bot_Req * 10000

                Next


                proyecto.Elementos.Muros.Lista_Muros(i).tw = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1).tw_Model
                proyecto.Elementos.Muros.Lista_Muros(i).Lw = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1).Lw_Model
                ' Hw = altura real (no la cota superior) y Ar = Hw/Lw.
                MurosMacroService.ActualizarAlturaYEsbeltez(proyecto.Elementos.Muros.Lista_Muros(i))
            Next

            Check_Secciones.Checked = True
        End If

        If proyecto.Elementos.Muros.Info_Fuerzas = True Then
            Tabla = Tabla_Fuerzas

            Dim Salto As Integer = Col_Fuerzas(3)

            Dim cols_M = ColumnaService.IndicesColumnasFuerzas(Tabla)
            Dim Col_Piso        As Integer = If(cols_M.ContainsKey("Story"),      cols_M("Story"),       0)
            Dim Col_Label       As Integer = If(cols_M.ContainsKey("Label"),      cols_M("Label"),       1)
            Dim Col_Combinacion As Integer = If(cols_M.ContainsKey("OutputCase"), cols_M("OutputCase"),  2)
            Dim Col_P           As Integer = If(cols_M.ContainsKey("P"),          cols_M("P"),           7)
            Dim Col_V2          As Integer = If(cols_M.ContainsKey("V2"),         cols_M("V2"),          8)
            Dim Col_V3          As Integer = If(cols_M.ContainsKey("V3"),         cols_M("V3"),          9)
            Dim Col_T           As Integer = If(cols_M.ContainsKey("T"),          cols_M("T"),          10)
            Dim Col_M2          As Integer = If(cols_M.ContainsKey("M2"),         cols_M("M2"),         11)
            Dim Col_M3          As Integer = If(cols_M.ContainsKey("M3"),         cols_M("M3"),         12)
            Dim Col_StepType    As Integer = cols_M("StepType")

            ' Helper: clave única de combinación.
            ' E17: usa el nombre tal cual ("SismoX Max", "SismoX Min")
            ' E23: si Step Type no está vacío lo añade como sufijo ("SismoX (Max)", "SismoX (Min)");
            '      si está vacío (cargas gravitacionales LinStatic) usa solo el nombre.
            Dim CombKey = Function(r As DataGridViewRow) As String
                              Dim nombre = If(r.Cells(Col_Combinacion).Value?.ToString(), "")
                              If Col_StepType >= 0 Then
                                  Dim stepVal = If(r.Cells(Col_StepType).Value?.ToString(), "").Trim()
                                  If Not String.IsNullOrEmpty(stepVal) Then Return $"{nombre} ({stepVal})"
                              End If
                              Return nombre
                          End Function

            ' Extraer claves únicas de combinación (incluyendo sufijo Step Type para E23)
            Dim valoresDistintos As List(Of String) = Tabla.Rows.OfType(Of DataGridViewRow)() _
                    .Skip(1) _
                    .Select(Function(r) CombKey(r)) _
                    .Where(Function(v) Not String.IsNullOrEmpty(v)) _
                    .Distinct().ToList()

            proyecto.Elementos.Muros.Lista_Combinaciones_Muros.Clear()
            For Each Comb As String In valoresDistintos
                proyecto.Elementos.Muros.Lista_Combinaciones_Muros.Add(Comb)
            Next

            ' Limpiar las combinaciones por sección antes de re-insertar.
            ' Sin este Clear, cada recarga de Pier Forces duplica las fuerzas y
            ' tanto CalculoFactorCapacidad como MuroCService leen las combinaciones
            ' por partida doble.
            For Each m In proyecto.Elementos.Muros.Lista_Muros
                If m.Lista_Secciones IsNot Nothing Then
                    For Each s In m.Lista_Secciones
                        If s.Lista_Combinaciones IsNot Nothing Then s.Lista_Combinaciones.Clear()
                    Next
                End If
            Next

            Dim PisosUnicos = proyecto.Elementos.Muros.Lista_Muros _
                .SelectMany(Function(m) m.Lista_Secciones.Select(Function(s) s.Piso)) _
                .Distinct().ToList()
            Dim CombinacionesUnicas = proyecto.Elementos.Muros.Lista_Combinaciones_Muros.ToList()

            ' Diccionario: clave = (Piso, Pier, CombKey) — clave ya incluye Step Type si E23
            ' Agrupar guardando TODAS las filas del grupo (antes solo First()),
            ' para identificar luego Top/Bot por la columna Location.
            Dim Col_Location As Integer = If(cols_M.ContainsKey("Location"), cols_M("Location"), -1)
            Dim TablaDict = Tabla.Rows.Cast(Of DataGridViewRow)() _
                .Where(Function(r) r.Cells(Col_Piso).Value IsNot Nothing) _
                .GroupBy(Function(r) New Key(
                    If(r.Cells(Col_Piso).Value?.ToString(), ""),
                    If(r.Cells(Col_Label).Value?.ToString(), ""),
                    CombKey(r)
                )) _
                .ToDictionary(Function(g) g.Key, Function(g) g.ToList())

            For Each Elemento As String In proyecto.Elementos.Muros.Lista_Muros.Select(Function(m) m.Name)
                For Each Piso As String In PisosUnicos
                    For Each Combinacion As String In CombinacionesUnicas
                        Dim key = New Key(Piso, Elemento, Combinacion)

                        If TablaDict.ContainsKey(key) Then
                            Dim grupo = TablaDict(key)
                            Dim topRow As DataGridViewRow = Nothing
                            Dim botRow As DataGridViewRow = Nothing
                            IdentificarTopBotConP(grupo, Col_Location, Col_P, topRow, botRow)

                            Dim P_top = Convert.ToSingle(topRow.Cells(Col_P).Value)
                            Dim P_bot = Convert.ToSingle(botRow.Cells(Col_P).Value)
                            Dim M3_top = Convert.ToSingle(topRow.Cells(Col_M3).Value)
                            Dim M3_bot = Convert.ToSingle(botRow.Cells(Col_M3).Value)
                            Dim V2_top = Convert.ToSingle(topRow.Cells(Col_V2).Value)
                            Dim V2_bot = Convert.ToSingle(botRow.Cells(Col_V2).Value)

                            ' Legacy abs: código previo lee .P / .M3 / .V2 absolutos.
                            ' Nuevos campos *_Top / *_Bot conservan el signo real para
                            ' que σ_I vs σ_D pueda calcularse correctamente.
                            Dim Fuerza As New SeccionMuro.Fuerzas_Elementos With {
                                .Name = Combinacion,
                                .P  = Math.Max(Math.Abs(P_top),  Math.Abs(P_bot)),
                                .V2 = Math.Max(Math.Abs(V2_top), Math.Abs(V2_bot)),
                                .V3 = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_V3).Value)), Math.Abs(Convert.ToSingle(botRow.Cells(Col_V3).Value))),
                                .T  = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_T).Value)),  Math.Abs(Convert.ToSingle(botRow.Cells(Col_T).Value))),
                                .M2 = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_M2).Value)), Math.Abs(Convert.ToSingle(botRow.Cells(Col_M2).Value))),
                                .M3 = Math.Max(Math.Abs(M3_top), Math.Abs(M3_bot)),
                                .P_Top = MuroCService.PDesdeETABS(P_top),   ' ETABS: compresión < 0 → ARCO: compresión > 0
                                .M3_Top = M3_top,
                                .V2_Top = V2_top,
                                .P_Bot = MuroCService.PDesdeETABS(P_bot),
                                .M3_Bot = M3_bot,
                                .V2_Bot = V2_bot,
                                .TieneFuerzasConSigno = True,
                                .P_ConSigno = True
                            }

                            Dim Seccion = proyecto.Elementos.Muros.Lista_Muros _
                                .FirstOrDefault(Function(m) m.Name = Elemento) _
                                ?.Lista_Secciones.FirstOrDefault(Function(s) s.Piso = Piso)
                            If Seccion IsNot Nothing Then
                                Seccion.Lista_Combinaciones.Add(Fuerza)
                            End If
                        End If
                    Next
                Next
            Next

            Check_Fuerzas.Checked = True


            ' Clear previo para evitar duplicados al recargar Pier Forces.
            Form_Opciones_Combinaciones.Lista_Combinaciones.Items.Clear()
            For Each Combinacion As String In CombinacionesUnicas
                Form_Opciones_Combinaciones.Lista_Combinaciones.Items.Add(Combinacion)
            Next
            Form_Opciones_Combinaciones.OpcionLlamado = "Muros"
            Form_Opciones_Combinaciones.Evaluacion = "Design"
            Form_Opciones_Combinaciones.ShowDialog()

            ' Después de la fase Análisis (Design), encadenar Sísmicas, ALR_G y ALR_D.
            If Form_Opciones_Combinaciones.DialogResult = DialogResult.OK Then
                ValidarCombinacionesC()
                EncadenarFase(CombinacionesUnicas, "Seismic", "Combinaciones Sismicas", "")

                If Form_Opciones_Combinaciones.DialogResult = DialogResult.OK Then
                    EncadenarFase(CombinacionesUnicas, "ALR_G", "Combinaciones ALR Gravitacional",
                                   "Selecciona combinaciones de servicio sin sismo para Pmax_G.")

                    If Form_Opciones_Combinaciones.DialogResult = DialogResult.OK Then
                        EncadenarFase(CombinacionesUnicas, "ALR_D", "Combinaciones ALR Dinámico",
                                       "Selecciona combinaciones con sismo para Pmax_D.")
                    End If
                End If
            End If


        End If

        If proyecto.Elementos.Muros.Info_Diseño = True Then
            Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(0).Name
        End If

        Obtencion_Macroparametros()
        _hayCambiosMuros = True
        Catch ex As FormatException
            Logger.Warning("Form_06_PagMuros.Button2_Click", "Dato de entrada inválido: " & ex.Message)
            MessageBox.Show("Verifique que los datos numéricos en las tablas sean válidos.", "Dato inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Catch ex As Exception
            Logger.Error(ex, "Form_06_PagMuros.Button2_Click", "Error al cargar datos de muros desde ETABS")
            MessageBox.Show("Error al leer la información. Revise el log para más detalles.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Arrow
        End Try

    End Sub

    Private Sub LlenarTabla_Diseno_Muros()
        proyecto.Elementos.Muros.Info_Diseño = True
        Dim OpenFileDialog As New OpenFileDialog
        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivos"
            .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*xlsx|Todos los archivos(*.*)|*.*"
            .Multiselect = False
            If .ShowDialog = Windows.Forms.DialogResult.OK Then
                Form_02_PagColumnas.Importar_Datos_de_Excel(.FileName, Tabla_Diseño_Flexo, "Diseño", "Pier")
            End If
        End With
    End Sub

    Private Sub LlenarTabla_Secciones()
        proyecto.Elementos.Muros.Info_Secciones = True
        Dim OpenFileDialog As New OpenFileDialog
        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivos"
            .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*xlsx|Todos los archivos(*.*)|*.*"
            .Multiselect = False
            If .ShowDialog = Windows.Forms.DialogResult.OK Then
                Form_02_PagColumnas.Importar_Datos_de_Excel(.FileName, Tabla_secciones, "Secciones", "Pier")
            End If
        End With
    End Sub

    Private Function LlenarTabla_Fuerzas() As Boolean
        proyecto.Elementos.Muros.Info_Fuerzas = True
        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivos"
            .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*xlsx|Todos los archivos(*.*)|*.*"
            .Multiselect = False
            If .ShowDialog = Windows.Forms.DialogResult.OK Then
                Form_02_PagColumnas.Importar_Datos_de_Excel(.FileName, Tabla_Fuerzas, "Fuerzas", "Pier")
                ' Si el mismo Excel trae los desplazamientos de piso (Story Max Over Avg Displacements),
                ' quedan en el proyecto para el laboratorio de EB, que si no los encuentra los pide.
                Try
                    Dim hoja = LaboratorioEB.DesplazamientosLab.CargarEnProyecto(.FileName, proyecto)
                    If hoja IsNot Nothing Then Logger.Info("Form_06_PagMuros.LlenarTabla_Fuerzas", $"Desplazamientos de piso cargados: {hoja}")
                Catch ex As Exception
                    Logger.Warning("Form_06_PagMuros.LlenarTabla_Fuerzas", "Desplazamientos de piso no legibles: " & ex.Message)
                End Try
                Return True
            End If
        End With
        Return False
    End Function

    ' Procesa Tabla_Fuerzas sin volver a tocar Diseño/Secciones ni abrir el dialog
    ' de combinaciones (el usuario ya hizo su selección en la carga inicial).
    ' Es el camino de "recarga": cambia las fuerzas pero preserva el estado.
    Private Sub ProcesarTablaFuerzas_Recarga()
        Dim Tabla As DataGridView = Tabla_Fuerzas
        If Tabla Is Nothing OrElse Tabla.Rows.Count < 2 Then
            MessageBox.Show("Tabla de Pier Forces vacía o sin cabecera.",
                             "Recargar Pier Forces", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim cols_M = ColumnaService.IndicesColumnasFuerzas(Tabla)
        Dim Col_Piso        As Integer = If(cols_M.ContainsKey("Story"),      cols_M("Story"),       0)
        Dim Col_Label       As Integer = If(cols_M.ContainsKey("Label"),      cols_M("Label"),       1)
        Dim Col_Combinacion As Integer = If(cols_M.ContainsKey("OutputCase"), cols_M("OutputCase"),  2)
        Dim Col_P           As Integer = If(cols_M.ContainsKey("P"),          cols_M("P"),           7)
        Dim Col_V2          As Integer = If(cols_M.ContainsKey("V2"),         cols_M("V2"),          8)
        Dim Col_V3          As Integer = If(cols_M.ContainsKey("V3"),         cols_M("V3"),          9)
        Dim Col_T           As Integer = If(cols_M.ContainsKey("T"),          cols_M("T"),          10)
        Dim Col_M2          As Integer = If(cols_M.ContainsKey("M2"),         cols_M("M2"),         11)
        Dim Col_M3          As Integer = If(cols_M.ContainsKey("M3"),         cols_M("M3"),         12)
        Dim Col_StepType    As Integer = cols_M("StepType")

        Dim CombKey = Function(r As DataGridViewRow) As String
                          Dim nombre = If(r.Cells(Col_Combinacion).Value?.ToString(), "")
                          If Col_StepType >= 0 Then
                              Dim stepVal = If(r.Cells(Col_StepType).Value?.ToString(), "").Trim()
                              If Not String.IsNullOrEmpty(stepVal) Then Return $"{nombre} ({stepVal})"
                          End If
                          Return nombre
                      End Function

        Dim valoresDistintos As List(Of String) = Tabla.Rows.OfType(Of DataGridViewRow)() _
                .Skip(1) _
                .Select(Function(r) CombKey(r)) _
                .Where(Function(v) Not String.IsNullOrEmpty(v)) _
                .Distinct().ToList()

        proyecto.Elementos.Muros.Lista_Combinaciones_Muros.Clear()
        For Each Comb As String In valoresDistintos
            proyecto.Elementos.Muros.Lista_Combinaciones_Muros.Add(Comb)
        Next

        ' Limpia las combinaciones por sección antes de re-insertar.
        For Each m In proyecto.Elementos.Muros.Lista_Muros
            If m.Lista_Secciones IsNot Nothing Then
                For Each s In m.Lista_Secciones
                    If s.Lista_Combinaciones IsNot Nothing Then s.Lista_Combinaciones.Clear()
                Next
            End If
        Next

        Dim PisosUnicos = proyecto.Elementos.Muros.Lista_Muros _
            .SelectMany(Function(m) m.Lista_Secciones.Select(Function(s) s.Piso)) _
            .Distinct().ToList()
        Dim CombinacionesUnicas = proyecto.Elementos.Muros.Lista_Combinaciones_Muros.ToList()

        Dim Col_Location As Integer = If(cols_M.ContainsKey("Location"), cols_M("Location"), -1)
        Dim TablaDict = Tabla.Rows.Cast(Of DataGridViewRow)() _
            .Where(Function(r) r.Cells(Col_Piso).Value IsNot Nothing) _
            .GroupBy(Function(r) New Key(
                If(r.Cells(Col_Piso).Value?.ToString(), ""),
                If(r.Cells(Col_Label).Value?.ToString(), ""),
                CombKey(r)
            )) _
            .ToDictionary(Function(g) g.Key, Function(g) g.ToList())

        ' CSV de diagnóstico: una fila por cada (muro × piso × combo) con los
        ' datos crudos de cómo se identificaron Top y Bot. Al final el usuario
        ' puede abrirlo en Excel y comparar contra el Excel original.
        Dim diagCsv As New System.Text.StringBuilder()
        diagCsv.AppendLine("Muro;Piso;Combinacion;GrupoSize;ColLocationDetectada;LocTop;LocBot;P_Top;P_Bot;M3_Top;M3_Bot;V2_Top;V2_Bot;MismoP;MismoM3")

        For Each Elemento As String In proyecto.Elementos.Muros.Lista_Muros.Select(Function(m) m.Name)
            For Each Piso As String In PisosUnicos
                For Each Combinacion As String In CombinacionesUnicas
                    Dim key = New Key(Piso, Elemento, Combinacion)
                    If TablaDict.ContainsKey(key) Then
                        Dim grupo = TablaDict(key)
                        Dim topRow As DataGridViewRow = Nothing
                        Dim botRow As DataGridViewRow = Nothing
                        IdentificarTopBotConP(grupo, Col_Location, Col_P, topRow, botRow)

                        Dim locTop = If(Col_Location >= 0, If(topRow.Cells(Col_Location).Value?.ToString(), ""), "(sin col)")
                        Dim locBot = If(Col_Location >= 0, If(botRow.Cells(Col_Location).Value?.ToString(), ""), "(sin col)")
                        Dim pTopStr = If(topRow.Cells(Col_P).Value?.ToString(), "")
                        Dim pBotStr = If(botRow.Cells(Col_P).Value?.ToString(), "")
                        Dim m3TopStr = If(topRow.Cells(Col_M3).Value?.ToString(), "")
                        Dim m3BotStr = If(botRow.Cells(Col_M3).Value?.ToString(), "")
                        Dim v2TopStr = If(topRow.Cells(Col_V2).Value?.ToString(), "")
                        Dim v2BotStr = If(botRow.Cells(Col_V2).Value?.ToString(), "")
                        diagCsv.AppendLine(String.Join(";", {
                            Elemento, Piso, Combinacion,
                            grupo.Count.ToString(),
                            Col_Location.ToString(),
                            locTop, locBot,
                            pTopStr, pBotStr,
                            m3TopStr, m3BotStr,
                            v2TopStr, v2BotStr,
                            If(pTopStr = pBotStr, "SI", "NO"),
                            If(m3TopStr = m3BotStr, "SI", "NO")
                        }))

                        Dim P_top = Convert.ToSingle(topRow.Cells(Col_P).Value)
                        Dim P_bot = Convert.ToSingle(botRow.Cells(Col_P).Value)
                        Dim M3_top = Convert.ToSingle(topRow.Cells(Col_M3).Value)
                        Dim M3_bot = Convert.ToSingle(botRow.Cells(Col_M3).Value)
                        Dim V2_top = Convert.ToSingle(topRow.Cells(Col_V2).Value)
                        Dim V2_bot = Convert.ToSingle(botRow.Cells(Col_V2).Value)

                        Dim Fuerza As New SeccionMuro.Fuerzas_Elementos With {
                            .Name = Combinacion,
                            .P  = Math.Max(Math.Abs(P_top),  Math.Abs(P_bot)),
                            .V2 = Math.Max(Math.Abs(V2_top), Math.Abs(V2_bot)),
                            .V3 = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_V3).Value)), Math.Abs(Convert.ToSingle(botRow.Cells(Col_V3).Value))),
                            .T  = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_T).Value)),  Math.Abs(Convert.ToSingle(botRow.Cells(Col_T).Value))),
                            .M2 = Math.Max(Math.Abs(Convert.ToSingle(topRow.Cells(Col_M2).Value)), Math.Abs(Convert.ToSingle(botRow.Cells(Col_M2).Value))),
                            .M3 = Math.Max(Math.Abs(M3_top), Math.Abs(M3_bot)),
                            .P_Top = MuroCService.PDesdeETABS(P_top),   ' ETABS: compresión < 0 → ARCO: compresión > 0
                            .M3_Top = M3_top,
                            .V2_Top = V2_top,
                            .P_Bot = MuroCService.PDesdeETABS(P_bot),
                            .M3_Bot = M3_bot,
                            .V2_Bot = V2_bot,
                            .TieneFuerzasConSigno = True,
                                .P_ConSigno = True
                        }

                        Dim Seccion = proyecto.Elementos.Muros.Lista_Muros _
                            .FirstOrDefault(Function(m) m.Name = Elemento) _
                            ?.Lista_Secciones.FirstOrDefault(Function(s) s.Piso = Piso)
                        If Seccion IsNot Nothing Then
                            Seccion.Lista_Combinaciones.Add(Fuerza)
                        End If
                    End If
                Next
            Next
        Next

        Check_Fuerzas.Checked = True
        proyecto.Elementos.Muros.Info_Fuerzas = True
        _hayCambiosMuros = True

        ' Guardar CSV de diagnóstico junto al .exe y ofrecer abrirlo.
        Try
            Dim rutaDiag = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(Reflection.Assembly.GetExecutingAssembly().Location),
                $"DiagnosticoPierForces_{DateTime.Now:yyyyMMdd_HHmmss}.csv")
            System.IO.File.WriteAllText(rutaDiag, diagCsv.ToString(), System.Text.Encoding.UTF8)

            Dim res = MessageBox.Show(
                $"Pier Forces procesadas." & vbCrLf & vbCrLf &
                $"Se generó un diagnóstico CSV en:" & vbCrLf & rutaDiag & vbCrLf & vbCrLf &
                "Contiene por cada (muro × piso × combinación) cómo se identificaron " &
                "Top y Bot, con los valores crudos. Las últimas dos columnas (MismoP, MismoM3) " &
                "indican si Top=Bot para esa combinación." & vbCrLf & vbCrLf &
                "¿Abrir el CSV ahora?",
                "Diagnóstico Pier Forces", MessageBoxButtons.YesNo, MessageBoxIcon.Information)
            If res = DialogResult.Yes Then
                Process.Start(New ProcessStartInfo(rutaDiag) With {.UseShellExecute = True})
            End If
        Catch ex As Exception
            Logger.Warning("Form_06_PagMuros.ProcesarTablaFuerzas_Recarga",
                            "No se pudo generar CSV diagnóstico: " & ex.Message)
        End Try
    End Sub

    ' Abre el diálogo de selección de combinaciones en cuatro fases:
    '   1. Análisis — flexo-compresión, cortante, elementos de borde (EB).
    '      El usuario debe elegir combinaciones puras (sin envolventes Max/Min)
    '      para no sobreestimar c en el chequeo de EB.
    '   2. Sísmicas — Sismo X y Sismo Y (para Vmax_S y chequeos sísmicos).
    '   3. ALR Gravitacional — combinaciones de servicio sin sismo (Pmax_G).
    '   4. ALR Dinámico — combinaciones con sismo (Pmax_D).
    Private Sub SeleccionarCombinaciones_Click(sender As Object, e As EventArgs)
        AbrirSelectorCombinaciones(mostrarAviso:=True)
    End Sub

    Private Sub AbrirSelectorCombinaciones(mostrarAviso As Boolean)
        If proyecto.Elementos.Muros.Lista_Combinaciones_Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Combinaciones_Muros.Count = 0 Then
            MessageBox.Show("No hay combinaciones cargadas. Importa primero las fuerzas (Pier Forces).",
                             "Seleccionar combinaciones", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        If mostrarAviso Then
            MessageBox.Show(
                "Vas a seleccionar las combinaciones en 4 fases:" & vbCrLf & vbCrLf &
                "  1. Análisis — flexo-compresión, cortante y EB (sin envolventes)." & vbCrLf &
                "     Luego validas qué combinaciones son de sismo X / Y para c." & vbCrLf &
                "  2. Sísmicas — Sismo X y Sismo Y." & vbCrLf &
                "  3. ALR Gravitacional — servicio sin sismo (Pmax_G)." & vbCrLf &
                "  4. ALR Dinámico — con sismo (Pmax_D)." & vbCrLf & vbCrLf &
                "En la fase 1 no incluyas envolventes (Max/Min): sobreestiman c en EB.",
                "Selección de combinaciones", MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If

        Dim CombinacionesUnicas = proyecto.Elementos.Muros.Lista_Combinaciones_Muros.ToList()

        If Not MostrarFaseCombinaciones("Design", "Combinaciones de Análisis (sin envolventes)",
                                        CombinacionesUnicas) Then Return
        ValidarCombinacionesC()

        If Not MostrarFaseCombinaciones("Seismic", "Combinaciones Sísmicas",
                                        CombinacionesUnicas) Then Return

        If Not MostrarFaseCombinaciones("ALR_G", "Combinaciones ALR Gravitacional",
                                        CombinacionesUnicas) Then Return

        MostrarFaseCombinaciones("ALR_D", "Combinaciones ALR Dinámico",
                                 CombinacionesUnicas)

        _hayCambiosMuros = True
    End Sub

    ' Identifica cuál fila del grupo es Top y cuál es Bot. Tres estrategias en
    ' orden de preferencia:
    '   1. Columna Location contiene "top" / "bot" (ETABS típico).
    '   2. Columna Station (E23) con valor numérico: mayor Z = Top.
    '   3. Heurística |P|: Bot tiene más carga axial que Top (peso propio
    '      acumulado). Solo se usa si (1) y (2) no funcionaron.
    '
    ' Requiere Col_P para la heurística (3).
    Private Sub IdentificarTopBotConP(grupo As List(Of DataGridViewRow),
                                       colLocation As Integer,
                                       colP As Integer,
                                       ByRef topRow As DataGridViewRow,
                                       ByRef botRow As DataGridViewRow)
        If grupo Is Nothing OrElse grupo.Count = 0 Then
            topRow = Nothing : botRow = Nothing : Return
        End If
        If grupo.Count = 1 Then
            topRow = grupo(0) : botRow = grupo(0) : Return
        End If

        ' Intento 1 y 2: por Location textual o numérica.
        If colLocation >= 0 Then
            Dim rowTopTxt As DataGridViewRow = Nothing
            Dim rowBotTxt As DataGridViewRow = Nothing
            Dim rowTopNum As DataGridViewRow = Nothing
            Dim rowBotNum As DataGridViewRow = Nothing
            Dim zMax As Single = Single.MinValue
            Dim zMin As Single = Single.MaxValue
            For Each r In grupo
                Dim v = If(r.Cells(colLocation).Value?.ToString(), "").Trim().ToLowerInvariant()
                If v.StartsWith("top") Then
                    rowTopTxt = r
                ElseIf v.StartsWith("bot") Then
                    rowBotTxt = r
                Else
                    Dim z As Single
                    If Single.TryParse(v, z) Then
                        If z > zMax Then
                            zMax = z : rowTopNum = r
                        End If
                        If z < zMin Then
                            zMin = z : rowBotNum = r
                        End If
                    End If
                End If
            Next
            topRow = If(rowTopTxt, rowTopNum)
            botRow = If(rowBotTxt, rowBotNum)
        End If

        ' Intento 3: por |P| (Bot tiene más compresión que Top).
        If (topRow Is Nothing OrElse botRow Is Nothing) AndAlso colP >= 0 AndAlso grupo.Count = 2 Then
            Dim p0 As Single, p1 As Single
            Single.TryParse(If(grupo(0).Cells(colP).Value?.ToString(), "0"), p0)
            Single.TryParse(If(grupo(1).Cells(colP).Value?.ToString(), "0"), p1)
            If Math.Abs(p0) > Math.Abs(p1) Then
                botRow = grupo(0) : topRow = grupo(1)
            ElseIf Math.Abs(p1) > Math.Abs(p0) Then
                topRow = grupo(0) : botRow = grupo(1)
            Else
                topRow = grupo(0) : botRow = grupo(1)   ' |P| iguales → first=Top
            End If
        End If

        ' Fallback final.
        If topRow Is Nothing Then topRow = grupo(0)
        If botRow Is Nothing Then botRow = grupo(grupo.Count - 1)
    End Sub

    ' Wrapper legacy sin Col_P (mantiene llamadas previas).
    Private Sub IdentificarTopBot(grupo As List(Of DataGridViewRow),
                                   colLocation As Integer,
                                   ByRef topRow As DataGridViewRow,
                                   ByRef botRow As DataGridViewRow)
        IdentificarTopBotConP(grupo, colLocation, -1, topRow, botRow)
    End Sub

    Private Function MostrarFaseCombinaciones(evaluacion As String, titulo As String,
                                               todas As List(Of String)) As Boolean
        Form_Opciones_Combinaciones.Lista_Combinaciones.Items.Clear()
        Form_Opciones_Combinaciones.Lista_Cargas_Design.Items.Clear()
        For Each c In todas
            Form_Opciones_Combinaciones.Lista_Combinaciones.Items.Add(c)
        Next
        Form_Opciones_Combinaciones.OpcionLlamado = "Muros"
        Form_Opciones_Combinaciones.Evaluacion = evaluacion
        Form_Opciones_Combinaciones.GroupBox2.Text = titulo
        Form_Opciones_Combinaciones.ShowDialog()
        Return (Form_Opciones_Combinaciones.DialogResult = DialogResult.OK)
    End Function

    ' Fase 1b: ARCO propone por el nombre qué combinaciones de diseño son de
    ' sismo X / Y principal (c del criterio por deformaciones, C.21.9.6.2) y el
    ' usuario las valida. Cancelar deja la propuesta automática vigente.
    Private Sub ValidarCombinacionesC()
        Try
            Using dlg As New Form_Muros_CombinacionesC()
                dlg.ShowDialog(Me)
            End Using
        Catch ex As Exception
            Logger.Error(ex, "Form_06_PagMuros.ValidarCombinacionesC")
        End Try
    End Sub

    ' Encadena una fase del diálogo con un mensaje opcional previo.
    ' Usada por Button2_Click para presentar la secuencia de 4 fases en la
    ' carga inicial de ETABS.
    Private Sub EncadenarFase(todas As List(Of String), evaluacion As String,
                               titulo As String, mensajePrevio As String)
        If Not String.IsNullOrEmpty(mensajePrevio) Then
            MessageBox.Show(mensajePrevio, titulo,
                             MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
        MostrarFaseCombinaciones(evaluacion, titulo, todas)
    End Sub

    ' Recarga de Pier Forces: típico cuando el usuario reemplaza el Excel de ETABS
    ' porque cambió la envolvente. Preserva refuerzo manual y secciones ya existentes;
    ' solo re-procesa el bloque Info_Fuerzas (NO dispara Button2_Click porque las
    ' tablas de Diseño/Secciones ya fueron consumidas en la carga inicial y provocan
    ' ArgumentOutOfRangeException al releerlas vacías).
    Private Sub RecargarPierForces_Click(sender As Object, e As EventArgs)
        If proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("No hay muros cargados. Primero importa el proyecto completo desde ETABS.",
                             "Recargar Pier Forces", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim combosDesignPrevias = proyecto.Elementos.Muros.ListA_Combinaciones_Design?.ToList()
        If combosDesignPrevias Is Nothing Then combosDesignPrevias = New List(Of String)()

        If Not LlenarTabla_Fuerzas() Then Return    ' usuario canceló el OpenFileDialog

        Me.Cursor = Cursors.WaitCursor
        Try
            ProcesarTablaFuerzas_Recarga()
        Catch ex As Exception
            Logger.Error(ex, "Form_06_PagMuros.RecargarPierForces_Click", "Error al procesar nuevas Pier Forces")
            MessageBox.Show("Error al procesar Pier Forces. Revise el log para más detalles.",
                             "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        Finally
            Me.Cursor = Cursors.Arrow
        End Try

        ' Validar que las combinaciones de diseño previamente seleccionadas sigan existiendo.
        Dim nuevoSet As New HashSet(Of String)(
            If(proyecto.Elementos.Muros.Lista_Combinaciones_Muros, New List(Of String)))
        Dim desaparecidas = combosDesignPrevias.Where(Function(c) Not nuevoSet.Contains(c)).ToList()
        If desaparecidas.Count > 0 Then
            MessageBox.Show(
                "Algunas combinaciones de diseño previamente seleccionadas no están en el nuevo archivo:" &
                vbCrLf & vbCrLf & "  • " & String.Join(vbCrLf & "  • ", desaparecidas) & vbCrLf & vbCrLf &
                "Vas a reseleccionar las combinaciones de los tres grupos.",
                "Combinaciones no encontradas", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End If

        ' Tras cargar nuevas fuerzas, obligar a revalidar la selección de
        ' combinaciones (Diseño / Sísmicas / EB). CRÍTICO: la lista EB puede
        ' cambiar entre proyectos y no debe heredarse ciegamente.
        AbrirSelectorCombinaciones(mostrarAviso:=True)

        ' Ofrecer re-verificación automática (recalcula c ARCO con la nueva envolvente).
        Dim yaVerificados = proyecto.Elementos.Muros.Lista_Muros.Any(Function(m) m.Ref_Modificado_Muros)
        If yaVerificados Then
            Dim res = MessageBox.Show(
                "Pier Forces recargadas. ¿Re-verificar todos los muros con la nueva envolvente?" & vbCrLf &
                "(Recalcula c ARCO y chequeos de EB; el refuerzo ingresado se mantiene.)",
                "Re-verificar", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            If res = DialogResult.Yes Then
                For Each m In proyecto.Elementos.Muros.Lista_Muros
                    If m.Ref_Modificado_Muros Then
                        Try
                            Form_06_00_PagInfoMuros.VerificarMuro_Publico(m)
                        Catch ex As Exception
                            Logger.Error(ex, "Form_06_PagMuros.RecargarPierForces", m.Name)
                        End Try
                    End If
                Next
            End If
        End If
    End Sub

    Private Sub Combo_Elementos_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Combo_Elementos.SelectedIndexChanged
        Try
            Tabla_Resumen.Rows.Clear()
            Tabla_Resumen.Columns.Clear()
            If proyecto.Elementos.Muros.Info_Diseño = True Then
                Tabla_Resumen.Columns.Add("Column1", "Elemento")
                Tabla_Resumen.Columns.Add("Column2", "Piso")
                Tabla_Resumen.Columns.Add("Column3", "Sección")
                Tabla_Resumen.Columns.Add("Column4", "Estación")
                Tabla_Resumen.Columns.Add("Column5", "Cuantia Requerida (%)")
            End If
            Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Name
            Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Lista_Secciones
            For i = 0 To (Seccion.Count - 1) * 2
                Tabla_Resumen.Rows.Add()
            Next


            If proyecto.Elementos.Muros.Info_Fuerzas = True Then
                Tabla_Resumen.Columns.Add("Column6", "Vu (kN)")
            End If
            If proyecto.Elementos.Muros.Info_Secciones = True Then
                Tabla_Resumen.Columns.Add("Column7", "tw (m)")
                Tabla_Resumen.Columns.Add("Column8", "Lw (m)")
                Tabla_Resumen.Columns.Add("Column9", "f'c (MPa)")
            End If
            'If Proyecto.Elementos.Info_Diseño = True Then
            '    Tabla_Resumen.Columns.Add("Column10", "C-Izq (m)")
            '    Tabla_Resumen.Columns.Add("Column11", "C-Der (m)")
            '    Tabla_Resumen.Columns.Add("Column12", "L.EB-Izq (m)")
            '    Tabla_Resumen.Columns.Add("Column13", "L.EB-Der (m)")
            '    Tabla_Resumen.Columns.Add("Column14", "Esf-Izq (MPa)")
            '    Tabla_Resumen.Columns.Add("Column15", "Esf-Der (MPa)")
            'End If

            If proyecto.Elementos.Muros.Info_Diseño = True Then
                Tabla_Resumen.Rows(0).Cells(0).Value = Elemento
                For i = 0 To (Seccion.Count - 1) * 2 Step 2
                    Dim N_Cont As Integer = 5
                    Tabla_Resumen.Rows(i).Cells(1).Value = Seccion(i / 2).Piso
                    Tabla_Resumen.Rows(i).Cells(2).Value = Seccion(i / 2).Seccion
                    Tabla_Resumen.Rows(i + 1).Cells(2).Value = Seccion(i / 2).Seccion
                    Tabla_Resumen.Rows(i).Cells(3).Value = "Top"
                    Tabla_Resumen.Rows(i + 1).Cells(3).Value = "Bottom"
                    Tabla_Resumen.Rows(i).Cells(4).Value = Format(Seccion(i / 2).Cuantia_Top_Req, "##,##0.00")
                    Tabla_Resumen.Rows(i + 1).Cells(4).Value = Format(Seccion(i / 2).Cuantia_Bot_Req, "##,##0.00")

                    If proyecto.Elementos.Muros.Info_Fuerzas = True Then
                        Tabla_Resumen.Rows(i).Cells(5).Value = Math.Round(Seccion(i / 2).Vu, 2)
                        N_Cont += 1
                    End If
                    If proyecto.Elementos.Muros.Info_Secciones = True Then
                        Tabla_Resumen.Rows(i).Cells(6).Value = Format(Seccion(i / 2).tw_Model, "##,##0.00")
                        Tabla_Resumen.Rows(i).Cells(7).Value = Format(Seccion(i / 2).Lw_Model, "##,##0.00")
                        Tabla_Resumen.Rows(i).Cells(8).Value = Seccion(i / 2).fc
                        N_Cont += 3
                    End If
                    'Tabla_Resumen.Rows(i).Cells(N_Cont).Value = Format(Seccion(i / 2).C_I_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont).Value = Format(Seccion(i / 2).C_I_Bot, "##,##0.00")
                    'Tabla_Resumen.Rows(i).Cells(N_Cont + 1).Value = Format(Seccion(i / 2).C_D_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont + 1).Value = Format(Seccion(i / 2).C_D_Bot, "##,##0.00")
                    'Tabla_Resumen.Rows(i).Cells(N_Cont + 2).Value = Format(Seccion(i / 2).LEB_I_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont + 2).Value = Format(Seccion(i / 2).LEB_I_Bot, "##,##0.00")
                    'Tabla_Resumen.Rows(i).Cells(N_Cont + 3).Value = Format(Seccion(i / 2).LEB_D_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont + 3).Value = Format(Seccion(i / 2).LEB_D_Bot, "##,##0.00")
                    'Tabla_Resumen.Rows(i).Cells(N_Cont + 4).Value = Format(Seccion(i / 2).Esf_I_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont + 4).Value = Format(Seccion(i / 2).Esf_I_Bot, "##,##0.00")
                    'Tabla_Resumen.Rows(i).Cells(N_Cont + 5).Value = Format(Seccion(i / 2).Esf_D_Top, "##,##0.00")
                    'Tabla_Resumen.Rows(i + 1).Cells(N_Cont + 5).Value = Format(Seccion(i / 2).Esf_D_Bot, "##,##0.00")

                Next
            End If

        Catch ex As Exception

        End Try
    End Sub


    Private Sub SaveAs(ByVal Objeto As Object)
        Try
            Dim dlg As New SaveFileDialog
            dlg.Filter = "Archivo|*.esm"
            dlg.Title = "Guardar Archivo"
            dlg.FileName = "Proyecto - " & If(proyecto.Info?.Nombre, "ARCO")
            If dlg.ShowDialog() <> DialogResult.OK Then Exit Sub
            proyecto.Ruta = Path.GetFullPath(dlg.FileName)
            Form_00_PaginaPrincipal.proyecto = proyecto
            Funciones_Programa.Serializar(dlg.FileName, Objeto)
            _hayCambiosMuros = False
            _ultimoGuardadoMuros = DateTime.Now
            MessageBox.Show("El archivo se guardó correctamente.", "Guardar Como",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show("Error al guardar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Public Sub Open()
        Dim dlg As New OpenFileDialog
        dlg.Filter = "Archivo|*.esm"
        dlg.Title = "Abrir Archivo"
        If dlg.ShowDialog() <> DialogResult.OK Then Exit Sub

        Try
            proyecto = Funciones_Programa.DeSerializar(Of Proyecto)(dlg.FileName)
        Catch
            Try
                Dim elementos = Funciones_Programa.DeSerializar(Of cElementos)(dlg.FileName)
                proyecto = New Proyecto()
                proyecto.Elementos = elementos
            Catch ex As Exception
                MessageBox.Show("No se pudo abrir el archivo." & vbCrLf & ex.Message,
                                "Error al abrir", MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End Try
        End Try

        proyecto.Ruta = dlg.FileName
        Form_00_PaginaPrincipal.proyecto = proyecto
        Form_00_PaginaPrincipal.SincronizarModulos()
        _hayCambiosMuros = False
        Rellenar_Columnas()
    End Sub

    Public Sub RefrescarDesdeProyecto()
        proyecto = Form_00_PaginaPrincipal.proyecto
        If proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then Return
        Combo_Elementos.Items.Clear()
        Form_06_01_ResultadosMuros.Combo_Elementos.Items.Clear()
        Rellenar_Columnas()
    End Sub

    Public Sub Rellenar_Columnas()
        For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
            Combo_Elementos.Items.Add(proyecto.Elementos.Muros.Lista_Muros(i).Name)
            Form_06_01_ResultadosMuros.Combo_Elementos.Items.Add(proyecto.Elementos.Muros.Lista_Muros(i).Name)
        Next
        If Combo_Elementos.Items.Count > 0 Then
            Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(0).Name
        End If
    End Sub

    Private Sub ToolStripMenuItem6_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem6.Click
        Open()
    End Sub

    Private Sub ToolStripMenuItem7_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem7.Click
        If String.IsNullOrEmpty(proyecto.Ruta) Then
            SaveAs(proyecto)
        Else
            Try
                Funciones_Programa.Serializar(proyecto.Ruta, proyecto)
                _hayCambiosMuros = False
                _ultimoGuardadoMuros = DateTime.Now
                MessageBox.Show("El archivo se guardó correctamente.", "Guardar",
                                MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Error al guardar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End If
    End Sub

    Private Sub ToolStripMenuItem8_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem8.Click
        SaveAs(proyecto)
    End Sub

    Private Sub ToolStripMenuItem4_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem4.Click


        If proyecto.Elementos.Muros.D_Techo_X > 0 Then
            Form_InfoDesignMuros.T_Dtecho_X.Text = Math.Round(proyecto.Elementos.Muros.D_Techo_X, 3)
            Form_InfoDesignMuros.T_Dtecho_Y.Text = Math.Round(proyecto.Elementos.Muros.D_Techo_Y, 3)
        End If

        Form_InfoDesignMuros.Show()
    End Sub

    Private Sub ToolStripMenuItem10_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem10.Click
        LlenarTabla_Diseno_Muros()
    End Sub

    Private Sub ToolStripMenuItem11_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem11.Click
        LlenarTabla_Secciones()
    End Sub

    Private Sub ToolStripMenuItem12_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem12.Click
        LlenarTabla_Fuerzas()
    End Sub

    Private Sub ToolStripMenuItem16_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem16.Click
        Form_06_00_PagInfoMuros.Show()
        Form_06_00_PagInfoMuros.WindowState = FormWindowState.Maximized
    End Sub

    Private Sub ToolStripMenuItem14_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem14.Click
        If proyecto.Elementos.Muros.Lista_Muros.Count > 0 Then
            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                Form_06_01_ResultadosMuros.Combo_Elementos.Items.Add(proyecto.Elementos.Muros.Lista_Muros(i).Name)
            Next
            Form_06_01_ResultadosMuros.Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(0).Name
        End If

        Form_06_01_ResultadosMuros.Show()
        Form_06_01_ResultadosMuros.WindowState = FormWindowState.Maximized
    End Sub

    Private Sub DiseñoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles DiseñoToolStripMenuItem.Click

        LlenarTabla_Diseno_Muros()

        Dim Tabla As DataGridView

        Dim Col_Diseno = ColumnaService.ColumnasDiseno("Pier")

        If proyecto.Elementos.Muros.Info_Diseño = True Then
            Tabla = Tabla_Diseño_Flexo

            Dim Col_Piso As Integer = 0
            Dim Col_Label As Integer = 1
            Dim Col_Seccion As Integer = 1
            Dim Salto As Integer = 2
            Dim Col_As_Req As Integer = 9
            Dim Col_Ash_Req As Integer = 15
            Dim Col_Esf_I As Integer = 16
            Dim Col_Esf_D As Integer = 17
            Dim Col_C_I As Integer = 20
            Dim Col_C_D As Integer = 22
            Dim Col_LEB_I As Integer = 24
            Dim Col_LEB_D As Integer = 25


            For i = 0 To 25
                Dim C As String = Tabla.Rows(0).Cells(i).Value.ToString
                If C.Contains("Required") Then
                    Col_As_Req = i
                End If
                If C.Contains("Shear Rebar") Then
                    Col_Ash_Req = i
                    Col_Esf_I = i + 1
                    Col_Esf_D = i + 2
                    Col_C_I = i + 5
                    Col_C_D = i + 7
                    Col_LEB_I = i + 9
                    Col_LEB_D = i + 10
                End If
            Next

            Dim Lista(2, 6) As Single

            For i = 2 To Tabla.Rows.Count() - 1 Step Salto
                If Tabla.Rows(i).Cells(0).Value <> String.Empty Then

                    For j = 0 To 5
                        If IsDBNull(Tabla.Rows(i).Cells(Col_C_I + j).Value) Or IsNothing(Tabla.Rows(i).Cells(Col_C_I + j).Value) Then
                            Lista(1, j) = 0
                        Else
                            Lista(1, j) = Tabla.Rows(i).Cells(Col_C_I + j).Value
                        End If
                        If IsDBNull(Tabla.Rows(i + 1).Cells(Col_C_I + j).Value) Or IsNothing(Tabla.Rows(i + 1).Cells(Col_C_I + j).Value) Then
                            Lista(2, j) = 0
                        Else
                            Lista(2, j) = Tabla.Rows(i + 1).Cells(Col_C_I + j).Value
                        End If
                    Next

                    ' Copia local: evita BC42324 (captura de la variable de iteración por la lambda).
                    Dim iLoc = i
                    Dim Muro_ = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Tabla.Rows(iLoc).Cells(Col_Label).Value)

                    Dim Seccion = Nothing
                    If Muro_ IsNot Nothing Then
                        Seccion = Muro_.Lista_Secciones.Find(Function(p) p.Piso = Tabla.Rows(iLoc).Cells(Col_Piso).Value)
                    End If

                    If Muro_ IsNot Nothing And Seccion IsNot Nothing Then
                        'Asignación de la cuantia leida de la hoja de Shear Wall Pier Summary
                        Seccion.Cuantia_Top_Req = Convert.ToSingle(Tabla.Rows(i).Cells(Col_As_Req).Value)
                        Seccion.Cuantia_Bot_Req = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_As_Req).Value)

                        'Asignación de la cuantia volumetrica leida de la hoja de Shear Wall Pier Summary
                        Seccion.AsH_Req_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Ash_Req).Value)
                        Seccion.AsH_Req_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Ash_Req).Value)

                        'Asignación de los esfuerzos del muro leido de la hoja de Shear Wall Pier Summary
                        Seccion.Esf_I_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Esf_I).Value)
                        Seccion.Esf_I_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Esf_I).Value)
                        Seccion.Esf_D_Top = Convert.ToSingle(Tabla.Rows(i).Cells(Col_Esf_D).Value)
                        Seccion.Esf_D_Bot = Convert.ToSingle(Tabla.Rows(i + Salto - 1).Cells(Col_Esf_D).Value)

                        'Asignación de la longitud del eje neutro del muro leido de la hoja de Shear Wall Pier Summary
                        Seccion.C_I_Top = Convert.ToSingle(Lista(1, 0))
                        Seccion.C_I_Bot = Convert.ToSingle(Lista(2, 0))
                        Seccion.C_D_Top = Convert.ToSingle(Lista(1, 2))
                        Seccion.C_D_Bot = Convert.ToSingle(Lista(2, 2))
                    End If
                End If
            Next

        End If


    End Sub

    Private _hayCambiosMuros As Boolean = False
    Private _ultimoGuardadoMuros As DateTime = DateTime.Now
    Private _timerAutoSaveMuros As New Timer With {.Interval = 60000}

    Private Sub Form_06_PagMuros_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim nuevaFuente As Font = New Font("Microsoft Sans Serif", 10, FontStyle.Bold)

        Dim Tabla = Tabla_Resumen
        For i = 0 To Tabla.ColumnCount - 1
            If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                Tabla.Columns(i).ReadOnly = True
                Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
            End If
        Next

        Dim itemAyuda As New ToolStripMenuItem("? Tablas ETABS")
        itemAyuda.ForeColor = Color.White
        itemAyuda.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler itemAyuda.Click, Sub(s, ev) Form_AyudaImportacion.MostrarModulo("Muros")
        Menu_Muros.Items.Add(itemAyuda)

        Dim itemParametros As New ToolStripMenuItem("Parámetros de diseño...")
        itemParametros.ForeColor = Color.White
        itemParametros.BackColor = Color.FromArgb(87, 87, 87)
        itemParametros.ToolTipText = "Configurar método de EB, fuente de c, mínimo prescriptivo NSR-10 C.21.9.6.2"
        AddHandler itemParametros.Click, Sub(s, ev)
                                             Using dlg As New Form_Muros_Opciones()
                                                 If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
                                             End Using
                                             ' Ventanas ya abiertas: que muestren lo mismo que saldrá en los reportes.
                                             For Each fr In Application.OpenForms.OfType(Of Form_06_01_ResultadosMuros)().ToList()
                                                 fr.RefrescarMuroActual()
                                             Next
                                             For Each fr In Application.OpenForms.OfType(Of Form_Muros_AuditoriaEB)().ToList()
                                                 fr.Refrescar()
                                             Next
                                         End Sub
        Menu_Muros.Items.Add(itemParametros)

        ' El laboratorio de EB vive en Resultados de muros → Herramientas.

        ' Sub-item "Fuerzas (Pier Forces)" en "Actualizar Información".
        ' Permite recargar la envolvente sin tocar refuerzo manual ni secciones ya ingresadas.
        Dim itemFuerzas As New ToolStripMenuItem("Fuerzas (Pier Forces)")
        itemFuerzas.ToolTipText = "Recargar Pier Forces (p. ej. envolvente actualizada) preservando refuerzo"
        AddHandler itemFuerzas.Click, AddressOf RecargarPierForces_Click
        ActualizarInformaciónToolStripMenuItem.DropDownItems.Add(itemFuerzas)

        ' Ítem "Combinaciones de diseño..." en la barra de menú principal.
        ' Permite abrir/revisar la selección de combinaciones (Design + Seismic)
        ' en cualquier momento, no solo durante la carga inicial.
        Dim itemCombos As New ToolStripMenuItem("Combinaciones de diseño...")
        itemCombos.ForeColor = Color.White
        itemCombos.BackColor = Color.FromArgb(87, 87, 87)
        itemCombos.ToolTipText = "Revisar o cambiar las combinaciones de diseño y sísmicas"
        AddHandler itemCombos.Click, AddressOf SeleccionarCombinaciones_Click
        Menu_Muros.Items.Add(itemCombos)

        Dim itemPlanta As New ToolStripMenuItem("Planta de Muros")
        itemPlanta.ForeColor = Color.White
        itemPlanta.BackColor = Color.FromArgb(87, 87, 87)
        itemPlanta.ToolTipText = "Vista en planta por piso con los muros escalados y coloreados por C/D"
        AddHandler itemPlanta.Click, AddressOf PlantaMuros_Click
        VerToolStripMenuItem.DropDownItems.Add(itemPlanta)

        Dim itemProt As New ToolStripMenuItem("Muros protagónicos…")
        itemProt.ForeColor = Color.White
        itemProt.BackColor = Color.FromArgb(87, 87, 87)
        itemProt.ToolTipText = "Elegir en planta los muros protagónicos y ajustar el criterio de selección"
        AddHandler itemProt.Click, Sub(s, ev) Form_Muros_Protagonicos.Abrir(Me, proyecto)
        VerToolStripMenuItem.DropDownItems.Add(itemProt)

        ' Evento compartido: hay que soltarlo al cerrar o el formulario queda vivo.
        AddHandler Form_Muros_Protagonicos.ProtagonicosCambiaron, AddressOf AlCambiarProtagonicos
        AddHandler Me.Disposed, Sub() RemoveHandler Form_Muros_Protagonicos.ProtagonicosCambiaron, AddressOf AlCambiarProtagonicos

        AddHandler _timerAutoSaveMuros.Tick, AddressOf AutoSaveMuros_Tick
        _timerAutoSaveMuros.Start()
        RefrescarDesdeProyecto()
    End Sub

    Private Sub AutoSaveMuros_Tick(sender As Object, e As EventArgs)
        If Not _hayCambiosMuros Then Exit Sub
        If String.IsNullOrEmpty(proyecto.Ruta) Then Exit Sub
        If (DateTime.Now - _ultimoGuardadoMuros).TotalMinutes < 10 Then Exit Sub
        Try
            Funciones_Programa.Serializar(proyecto.Ruta, proyecto)
            _ultimoGuardadoMuros = DateTime.Now
            _hayCambiosMuros = False
        Catch
        End Try
    End Sub

    Private Sub Form_06_PagMuros_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
        If Not _hayCambiosMuros Then Exit Sub
        Dim r = MessageBox.Show("Hay cambios sin guardar. ¿Guardar antes de cerrar?",
                                "Cerrar", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning)
        If r = DialogResult.Yes Then ToolStripMenuItem7_Click(sender, e)
        If r = DialogResult.Cancel Then e.Cancel = True
    End Sub

    Private Sub ReportesToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ReportesToolStripMenuItem.Click

        If proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("Primero importe y procese los datos de muros.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim form As New Form_Reporte_Resumen_Muros() With {
            .Muros = proyecto.Elementos.Muros.Lista_Muros
        }
        form.Show(Me)

    End Sub

    Private Sub ResumenEjecutivoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ResumenEjecutivoToolStripMenuItem.Click

        If proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("Primero importe y procese los datos de muros.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim form As New Form_Reporte_Ejecutivo_Muros() With {
            .Muros = proyecto.Elementos.Muros.Lista_Muros
        }
        form.Show(Me)

    End Sub

    Private Sub GráficasToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles GráficasToolStripMenuItem.Click

        If proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("Primero importe y procese los datos de muros.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim form As New Form_Graficos_Muros()
        form.Show(Me)

    End Sub

    Private Sub PlantaMuros_Click(sender As Object, e As EventArgs)

        If proyecto Is Nothing OrElse proyecto.Elementos.Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("Primero importe y procese los datos de muros.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim form As New Form_Planta_Muros() With {
            .Proyecto = proyecto,
            .GridLines = proyecto?.Elementos?.Grids?.GridLines
        }
        form.Show(Me)

    End Sub

    Private Sub UnirArchivosToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles UnirArchivosToolStripMenuItem.Click

        Dim Open As New OpenFileDialog
        Open.Filter = "Archivo|*.esm"
        Open.Title = "Abrir Archivo"
        Open.ShowDialog()
        If Open.FileName <> String.Empty Then
            Dim Proyecto_1 As New Proyecto
            Proyecto_1 = Funciones_Programa.DeSerializar(Of Proyecto)(Open.FileName)

            Dim muros_SinRef = proyecto.Elementos.Muros.Lista_Muros.FindAll(Function(muro) muro.Lista_Secciones(0).AsH_Col = 0)
            Dim muros_ConRef = Proyecto_1.Elementos.Muros.Lista_Muros.FindAll(Function(muro) muro.Lista_Secciones(0).AsH_Col > 0)

            For i = 0 To muros_SinRef.Count() - 1
                ' Copia local: evita BC42324 (captura de la variable de iteración por la lambda).
                Dim iLoc = i
                Dim Muro = muros_ConRef.Find(Function(p) p.Name = muros_SinRef(iLoc).Name)

                If Muro IsNot Nothing Then
                    Dim index = proyecto.Elementos.Muros.Lista_Muros.FindIndex(Function(p) p.Name = Muro.Name)

                    If index <> -1 Then
                        proyecto.Elementos.Muros.Lista_Muros(index) = Muro
                    End If
                End If

            Next

        End If

    End Sub

    Private Sub SeccionesDeMurosToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles SeccionesDeMurosToolStripMenuItem.Click

        LlenarTabla_Secciones()

        Dim Tabla As DataGridView

        Dim Col_Secciones = ColumnaService.ColumnasSecciones("Pier")

        If proyecto.Elementos.Muros.Info_Secciones = True Then

            Tabla = Tabla_secciones

            Dim Col_Piso As Integer = Col_Secciones(0)
            Dim Col_Name As Integer = Col_Secciones(1)
            Dim Col_Material As Integer = Col_Secciones(2)
            Dim Col_B As Integer = Col_Secciones(3)
            Dim Col_H As Integer = Col_Secciones(4)

            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros(i).Name

                For Np = 0 To proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1
                    For j = 2 To Tabla.Rows.Count - 1
                        If Tabla.Rows(j).Cells(Col_Name).Value <> String.Empty And Tabla.Rows(j).Cells(Col_Name).Value = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Seccion And Tabla.Rows(j).Cells(Col_Piso).Value = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Piso Then
                            ' En metros, igual que la importación inicial (la empresa exporta
                            ' siempre en m). Hasta 2026-11-27 aquí se dividía por 1000 y este
                            ' menú dejaba espesores de 0.0003 m.
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model = Math.Min(Convert.ToSingle(Tabla.Rows(j).Cells(Col_B).Value), Convert.ToSingle(Tabla.Rows(j).Cells(Col_H).Value))
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model = Math.Max(Convert.ToSingle(Tabla.Rows(j).Cells(Col_B).Value), Convert.ToSingle(Tabla.Rows(j).Cells(Col_H).Value))
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Planos = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Planos = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).fc = Convert.ToSingle(Mid(Tabla.Rows(j).Cells(Col_Material).Value, 1, 2))
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Direccion_Muro =
                                MuroCombinacionesCService.DireccionPorAngulo(Convert.ToDouble(Tabla.Rows(j).Cells(2).Value))
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Altura = Convert.ToSingle(Tabla.Rows(j).Cells(15).Value)
                            ' Cotas (CGBotZ / CGTopZ), igual que la importación inicial: la altura
                            ' real del muro (Hw) sale de ellas.
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Coor_Z_Bot = Convert.ToSingle(Tabla.Rows(j).Cells(12).Value)
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Coor_Z_Top = Convert.ToSingle(Tabla.Rows(j).Cells(15).Value)

                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).As_Top_Req = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Cuantia_Top_Req * 10000
                            proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).As_Bot_Req = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).tw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Lw_Model * proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(Np).Cuantia_Bot_Req * 10000

                            Exit For
                        End If
                    Next
                Next
                proyecto.Elementos.Muros.Lista_Muros(i).tw = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1).tw_Model
                proyecto.Elementos.Muros.Lista_Muros(i).Lw = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones(proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.Count - 1).Lw_Model
                ' Hw = altura real (no la cota superior) y Ar = Hw/Lw.
                MurosMacroService.ActualizarAlturaYEsbeltez(proyecto.Elementos.Muros.Lista_Muros(i))
            Next
        End If


    End Sub


    Private Sub ReporteInicialToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ReporteInicialToolStripMenuItem.Click

        If proyecto Is Nothing OrElse proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("Primero calcule los muros del proyecto (botón Calcular) para poder generar el reporte.",
                             "Reporte Inicial de Muros", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Form_InformeEstadoMuros.Mostrar(proyecto)

    End Sub

    Public Sub Obtencion_Macroparametros()

        Dim Comb_G As String
        ' Comb_D eliminada (BC42024): solo se usa en las líneas comentadas 920 y 935.

        ' Combinaciones del cortante sísmico por dirección (MurosMacroService):
        ' fase "Sísmicas" con sismo principal en la dirección; si no, las de c.
        Dim combosSismoX = MurosMacroService.CombinacionesSismo(proyecto.Elementos.Muros, eNumeradores.eDireccion.X)
        Dim combosSismoY = MurosMacroService.CombinacionesSismo(proyecto.Elementos.Muros, eNumeradores.eDireccion.Y)
        If combosSismoX.Count = 0 OrElse combosSismoY.Count = 0 Then
            Logger.Warning("Form_06_PagMuros.Obtencion_Macroparametros",
                $"Sin combinaciones de sismo reconocidas (X: {combosSismoX.Count}, Y: {combosSismoY.Count}). " &
                "El %Vbasal sísmico de esa dirección queda en 0.")
        End If

        For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
            Dim seccionMenorZ As SeccionMuro = proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones.OrderBy(Function(seccion) seccion.Coor_Z_Bot).First()
            Dim PisoBase As String = seccionMenorZ.Piso

            Comb_G = proyecto.Elementos.Muros.Lista_Combinaciones_Muros.FirstOrDefault(Function(comb) comb.ToUpper().Contains("CM") And comb.ToUpper().Contains("CV"))
            'Comb_D = Proyecto.Elementos.Muros.Lista_Combinaciones_Muros.FirstOrDefault(Function(comb) comb.ToUpper().Contains("ENV") And comb.ToUpper().Contains("MIN"))

            proyecto.Elementos.Muros.Lista_Muros(i).fc_Base = seccionMenorZ.fc
            ' Corrige Hw/Ar de proyectos guardados con Hw = cota superior.
            MurosMacroService.ActualizarAlturaYEsbeltez(proyecto.Elementos.Muros.Lista_Muros(i))
            proyecto.Elementos.Muros.Lista_Muros(i).Vmax_S = MurosMacroService.VmaxSeccion(seccionMenorZ,
                If(seccionMenorZ.Direccion_Muro = eNumeradores.eDireccion.Y, combosSismoY, combosSismoX))

            ' Pmax_G y Pmax_D vienen ahora de listas seleccionadas por el usuario
            ' (Lista_Combinaciones_ALR_G / _D). Fallback: autodetect por nombre para
            ' ALR_G y Combinaciones_Design para ALR_D (compat con proyectos viejos).
            Dim combosALR_G = proyecto.Elementos.Muros.Lista_Combinaciones_ALR_G
            If combosALR_G Is Nothing OrElse combosALR_G.Count = 0 Then
                Dim fallbackG = seccionMenorZ.Lista_Combinaciones.Where(Function(p) p.Name = Comb_G).ToList()
                proyecto.Elementos.Muros.Lista_Muros(i).Pmax_G = If(fallbackG.Any(), fallbackG.Max(Function(p) Math.Abs(p.P)), 0)
            Else
                Dim listG = seccionMenorZ.Lista_Combinaciones.Where(Function(p) combosALR_G.Contains(p.Name)).ToList()
                proyecto.Elementos.Muros.Lista_Muros(i).Pmax_G = If(listG.Any(), listG.Max(Function(p) Math.Abs(p.P)), 0)
            End If

            Dim combosALR_D = proyecto.Elementos.Muros.Lista_Combinaciones_ALR_D
            If combosALR_D Is Nothing OrElse combosALR_D.Count = 0 Then
                combosALR_D = proyecto.Elementos.Muros.ListA_Combinaciones_Design
            End If
            Dim listD = seccionMenorZ.Lista_Combinaciones.Where(Function(p) combosALR_D.Contains(p.Name)).ToList()
            proyecto.Elementos.Muros.Lista_Muros(i).Pmax_D = If(listD.Any(), listD.Max(Function(p) Math.Abs(p.P)), 0)

            For Each sec In proyecto.Elementos.Muros.Lista_Muros(i).Lista_Secciones
                Dim combsD = sec.Lista_Combinaciones.Where(Function(c) proyecto.Elementos.Muros.ListA_Combinaciones_Design.Contains(c.Name)).ToList()
                If combsD.Any() Then
                    sec.Vu = combsD.Max(Function(c) Math.Abs(c.V2))
                End If
            Next

            'Proyecto.Elementos.Muros.Lista_Muros(i).Pmax_D = seccionMenorZ.Lista_Combinaciones.Where(Function(p) p.Name = Comb_D).Max(Function(p) Math.Abs(p.P))
            proyecto.Elementos.Muros.Lista_Muros(i).ALR_G = proyecto.Elementos.Muros.Lista_Muros(i).Pmax_G / (seccionMenorZ.fc * 1000 * seccionMenorZ.Lw_Model * seccionMenorZ.tw_Model)
            proyecto.Elementos.Muros.Lista_Muros(i).ALR_D = proyecto.Elementos.Muros.Lista_Muros(i).Pmax_D / (seccionMenorZ.fc * 1000 * seccionMenorZ.Lw_Model * seccionMenorZ.tw_Model)
            proyecto.Elementos.Muros.Lista_Muros(i).Porc_Vs_Geo = proyecto.Elementos.Muros.Lista_Muros(i).tw * proyecto.Elementos.Muros.Lista_Muros(i).Lw * proyecto.Elementos.Muros.Lista_Muros(i).Lw
            proyecto.Elementos.Muros.Lista_Muros(i).Ag_M = proyecto.Elementos.Muros.Lista_Muros(i).tw * proyecto.Elementos.Muros.Lista_Muros(i).Lw

        Next

        Dim VB_S_T_X As Single = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.X).Sum(Function(p) p.Vmax_S)
        Dim VB_S_T_Y As Single = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.Y).Sum(Function(p) p.Vmax_S)

        Dim Porc_Geo_X As Single = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.X).Sum(Function(p) p.Porc_Vs_Geo)
        Dim Porc_Geo_Y As Single = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.Y).Sum(Function(p) p.Porc_Vs_Geo)

        For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
            ' Fraccion: total 0 → 0 (antes ÷0 → NaN/Infinity en tablas y gráficas).
            Dim mi = proyecto.Elementos.Muros.Lista_Muros(i)
            If mi.Direccion = eNumeradores.eDireccion.X Then
                mi.Porc_Vs = MurosMacroService.Fraccion(mi.Vmax_S, VB_S_T_X)
                mi.Porc_Vs_Geo = MurosMacroService.Fraccion(mi.Porc_Vs_Geo, Porc_Geo_X)
            Else
                mi.Porc_Vs = MurosMacroService.Fraccion(mi.Vmax_S, VB_S_T_Y)
                mi.Porc_Vs_Geo = MurosMacroService.Fraccion(mi.Porc_Vs_Geo, Porc_Geo_Y)
            End If
        Next

        ' Densidad = ΣAg muros / área de planta (Información General); IM = densidad / pisos.
        ' Los pisos se cuentan de los muros: Info.NPisos no se asigna en ningún lado.
        MurosMacroService.ActualizarDensidades(proyecto.Elementos.Muros, proyecto.Info.Area)
        If proyecto.Info.Area <= 0 Then
            Logger.Warning("Form_06_PagMuros.Obtencion_Macroparametros",
                "Área de planta = 0 en Información General: densidad e IM de muros quedan en 0.")
        End If

        Dim List_X As List(Of Muro) = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.X).OrderByDescending(Function(seccion) seccion.Porc_Vs).ToList()
        Dim List_Y As List(Of Muro) = proyecto.Elementos.Muros.Lista_Muros.Where(Function(p) p.Direccion = eNumeradores.eDireccion.Y).OrderByDescending(Function(seccion) seccion.Porc_Vs).ToList()

        Llenar_Tablas_Macroparametros(Tabla_Parametros, List_X, List_Y)
        Funciones_00_Varias.EstiloTabla(Tabla_Parametros)

        MurosMacroService.ActualizarProtagonicos(proyecto.Elementos.Muros)
        MostrarProtagonicos()

        Func_Muros.GraficoArMuros(Grafico_Ar, 14, 12, 12)

        'DibujarRectangulos()

    End Sub

    ''' <summary>Tabla y gráficas de protagónicos con la clasificación actual de los muros.</summary>
    Private Sub MostrarProtagonicos()
        Dim prot = Function(dirr As eNumeradores.eDireccion) MurosMacroService.OrdenadosPorVb(proyecto.Elementos.Muros.Lista_Muros, dirr).
                                                             Where(Function(m) m.TipoMuro = eNumeradores.eTipoMuro.Protagonico).ToList()
        Llenar_Tablas_Macroparametros(Tabla_Muros_Protagonicos, prot(eNumeradores.eDireccion.X), prot(eNumeradores.eDireccion.Y))
        Funciones_00_Varias.EstiloTabla(Tabla_Muros_Protagonicos)

        Func_Muros.CalcularGeometriaMuros()
        Func_Muros.GraficosMurosPlanta(Figura_Muros_Tw, Figura_Muros_Protagonicos)
        Func_Muros.GraficoPorcentajeMuros(Grafico_MurosProtagonicos, 14, 12, 12)
    End Sub

    ''' <summary>Otra ventana (selector, parámetros, reporte) cambió los protagónicos.</summary>
    Private Sub AlCambiarProtagonicos()
        If Me.IsDisposed Then Return
        proyecto = Form_00_PaginaPrincipal.proyecto
        _hayCambiosMuros = True
        If proyecto?.Elementos?.Muros?.Lista_Muros Is Nothing OrElse
           Not proyecto.Elementos.Muros.Lista_Muros.Any(Function(m) m.Porc_Vs > 0) Then Return
        Try
            MostrarProtagonicos()
        Catch ex As Exception
            Logger.Error(ex, "Form_06_PagMuros.AlCambiarProtagonicos")
        End Try
    End Sub

    Public Sub AjustarGroupBoxesEnTabPage()
        ' Obtener el tamaño del TabPage9
        Dim tabPageHeight As Integer = TabPage9.Height
        Dim tabPageWidth As Integer = TabPage9.Width

        ' Calcular la altura que debe tener cada GroupBox
        Dim groupBoxHeight As Integer = tabPageHeight \ 2

        ' Ajustar el tamaño y la posición de GroupBox2
        With GroupBox2
            .Width = tabPageWidth ' Ocupa todo el ancho del TabPage
            .Height = groupBoxHeight ' Ocupa la mitad de la altura del TabPage
            .Location = New Point(0, 0) ' Posición en la parte superior
        End With

        ' Ajustar el tamaño y la posición de GroupBox3
        With GroupBox3
            .Width = tabPageWidth ' Ocupa todo el ancho del TabPage
            .Height = groupBoxHeight ' Ocupa la mitad de la altura del TabPage
            .Location = New Point(0, groupBoxHeight) ' Posición en la parte inferior
        End With
    End Sub


    Public Sub Llenar_Tablas_Macroparametros(ByVal Tabla As DataGridView, ByVal List_X As List(Of Muro), ByVal List_Y As List(Of Muro))

        Tabla.Columns.Clear()

        Tabla.Columns.Add("C_01", "Muro")
        Tabla.Columns.Add("C_02", "Dirección")
        Tabla.Columns.Add("C_03", "Lw (m)")
        Tabla.Columns.Add("C_04", "tw (m)")
        Tabla.Columns.Add("C_05", "Hw (m)")
        Tabla.Columns.Add("C_06", "f'c (MPa)")
        Tabla.Columns.Add("C_07", "Pmax-G (kN)")
        Tabla.Columns.Add("C_08", "ALR-G (%)")
        Tabla.Columns.Add("C_09", "Pmax-D (kN)")
        Tabla.Columns.Add("C_10", "ALR-D")
        Tabla.Columns.Add("C_11", "Vmax (kN)")
        Tabla.Columns.Add("C_12", "% Vbasal Geo. (%)")
        Tabla.Columns.Add("C_13", "% Vbasal Sis. (%)")
        Tabla.Columns.Add("C_14", "Ar")

        For Each Muro As Muro In List_X
            Tabla.Rows.Add(Muro.Name, Muro.Direccion,
                        Math.Round(Muro.Lw, 2), Math.Round(Muro.tw, 2), Math.Round(Muro.Hw, 2), Math.Round(Muro.fc_Base, 1), Math.Round(Muro.Pmax_G, 0), Math.Round(Muro.ALR_G * 100, 1),
                        Math.Round(Muro.Pmax_D, 0), Math.Round(Muro.ALR_D * 100, 1), Math.Round(Muro.Vmax_S, 2), Math.Round(Muro.Porc_Vs_Geo * 100, 2), Math.Round(Muro.Porc_Vs * 100, 2),
                        Math.Round(Muro.Ar, 1))
        Next

        For Each Muro As Muro In List_Y
            Tabla.Rows.Add(Muro.Name, Muro.Direccion,
                        Math.Round(Muro.Lw, 2), Math.Round(Muro.tw, 2), Math.Round(Muro.Hw, 2), Math.Round(Muro.fc_Base, 1), Math.Round(Muro.Pmax_G, 0), Math.Round(Muro.ALR_G * 100, 1),
                        Math.Round(Muro.Pmax_D, 0), Math.Round(Muro.ALR_D * 100, 1), Math.Round(Muro.Vmax_S, 2), Math.Round(Muro.Porc_Vs_Geo * 100, 2), Math.Round(Muro.Porc_Vs * 100, 2),
                        Math.Round(Muro.Ar, 1))
        Next



    End Sub

    Private Sub Crear_Subgrafico()

        Func_Muros.GraficoPorcentajeMuros(Grafico_MurosProtagonicos, 14, 12, 12)

    End Sub

    Private Sub DibujarRectangulos(ByVal Figura_Tw As PictureBox, ByVal Figura_Protagonicos As PictureBox)
        Figura_Tw.Refresh()
        Figura_Protagonicos.Refresh()

        '================== DEFINICIÓN DE COLORES, ESTILOS Y LAPICES PARA DIBUJO ==========================
        Dim Letra As New System.Drawing.Font("Arial", 10, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim Letra_12 As New System.Drawing.Font("Arial", 12, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim Letra_14 As New System.Drawing.Font("Arial", 14, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim Letra_16 As New System.Drawing.Font("Arial", 16, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim Letra_18 As New System.Drawing.Font("Arial", 18, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim CorR As New SolidBrush(Color.Red)
        Dim Pen_R As New Pen(Color.Red)
        Dim Pen_Black As New Pen(Color.Black)
        Dim Pen_Black_Line As New Pen(Color.Black)
        Pen_Black_Line.Width = 2
        Dim Pen_Blue As New Pen(Color.FromArgb(0, 0, 255))
        Dim Pen_Green As New Pen(Color.Green)
        Dim Pen_Orange As New Pen(Color.Orange)
        Dim Pen_Orangered As New Pen(Color.OrangeRed)
        Dim Pen_Magenta As New Pen(Color.Magenta)
        Dim Pen_Skyblue As New Pen(Color.SkyBlue)

        '=================== DEFINICIÓN DE DIMENSIONES DE EDIFICIO Y ESPACIO DE TRABAJO ===================
        Dim Len_X_Edificio As Single = MaxCoorX - MinCoorX
        Dim Len_Y_Edificio As Single = MaxCoorY - MinCoorY
        Dim W_Tablero As Single = Figura_Tw.Width
        Dim H_Tablero As Single = Figura_Tw.Height
        Dim W_Grafico As Single = W_Tablero
        Dim H_Grafico As Single = Figura_Tw.Height * 10 / 11
        Dim W_Leyenda As Single = W_Tablero
        Dim H_Leyenda As Single = Figura_Tw.Height / 11

        Dim W_Medida_X As Single = W_Grafico * 14 / 15
        Dim H_Medida_X As Single = H_Grafico / 15

        Dim W_Medida_Y As Single = W_Grafico / 15
        Dim H_Medida_Y As Single = H_Grafico * 12 / 13

        Dim W_Grafico_Final As Single = W_Grafico * 14 / 15
        Dim CooX_Grafico_Final As Single = W_Grafico / 15
        Dim H_Grafico_Final As Single = H_Grafico * 14 / 15


        Dim Rel_Aspect = Len_X_Edificio / Len_Y_Edificio
        Dim F_escala As Single = W_Grafico_Final / Len_X_Edificio
        If Len_X_Edificio < Len_Y_Edificio Then
            F_escala = H_Grafico_Final / Len_Y_Edificio
        End If

        Dim Coor_X_Base As Single = W_Medida_Y
        Dim Coor_Y_Base As Single = H_Medida_Y
        Dim Coor_X_Edificio As Single = MinCoorX
        Dim Coor_Y_Edificio As Single = MaxCoorY - MinCoorY

        '====================  GRÁFICO DE MUROS CON VARIACIÓN DE ESPESOR =====================
        Dim bmp As New Bitmap(Figura_Tw.Width, Figura_Tw.Height)

        Using g As Graphics = Graphics.FromImage(bmp)
            g.Clear(Color.White)

            Dim List_tw As New List(Of String)
            Dim List_Colors As New List(Of Brush)

            Dim Coor_X_Min = 0.95 * CooX_Grafico_Final + Coor_X_Edificio * F_escala
            Dim Coor_X_Max = 0.95 * CooX_Grafico_Final + Len_X_Edificio * F_escala

            Dim Coor_Y_Min = 0
            Dim Coor_Y_Max = Coor_Y_Edificio * F_escala

            For Each rectangulo In Rectangulos
                Dim CoorX_Real As Single = rectangulo.CoorX - Coor_X_Edificio
                Dim CoorY_Real As Single = Coor_Y_Edificio - (rectangulo.CoorY - MinCoorY)

                Dim x_Centro As Single = 0.95 * CooX_Grafico_Final + CoorX_Real * F_escala
                Dim x As Single = 0.95 * CooX_Grafico_Final + (CoorX_Real - rectangulo.Largo / 2) * F_escala

                Dim y_Centro As Single = CoorY_Real * F_escala
                Dim y As Single = (CoorY_Real - rectangulo.Espesor / 2) * F_escala

                Dim Pencil As Pen
                Dim Colors As Brush

                If Math.Round(Math.Min(rectangulo.Espesor, rectangulo.Largo), 2) = 0.2 Then
                    Pencil = Pen_Green
                    List_tw.Add("0.20")
                    Colors = Brushes.Green
                ElseIf Math.Round(Math.Min(rectangulo.Espesor, rectangulo.Largo), 2) = 0.15 Then
                    Pencil = Pen_Blue
                    List_tw.Add("0.15")
                    Colors = Brushes.Blue
                ElseIf Math.Round(Math.Min(rectangulo.Espesor, rectangulo.Largo), 2) = 0.12 Then
                    Pencil = Pen_Magenta
                    List_tw.Add("0.12")
                    Colors = Brushes.Magenta
                ElseIf Math.Round(Math.Min(rectangulo.Espesor, rectangulo.Largo), 2) = 0.1 Then
                    Pencil = Pen_Skyblue
                    List_tw.Add("0.10")
                    Colors = Brushes.SkyBlue
                ElseIf Math.Round(Math.Min(rectangulo.Espesor, rectangulo.Largo), 2) = 0.25 Then
                    Pencil = Pen_Orangered
                    List_tw.Add("0.25")
                    Colors = Brushes.OrangeRed
                Else
                    Pencil = Pen_Black
                    List_tw.Add("Other")
                    Colors = Brushes.Black
                End If
                g.FillRectangle(Colors, x, y, rectangulo.Largo * F_escala, rectangulo.Espesor * F_escala)
                g.DrawRectangle(Pencil, x, y, rectangulo.Largo * F_escala, rectangulo.Espesor * F_escala)

                g.DrawString(rectangulo.Name, Letra_12, Brushes.Black, New PointF(x_Centro, y_Centro))

                Dim Y_Linea As Single = Coor_Y_Max * 1.1
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Min, Y_Linea), New PointF(Coor_X_Max, Y_Linea))
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Min, Y_Linea + 10), New PointF(Coor_X_Min, Y_Linea - 10))
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Max, Y_Linea + 10), New PointF(Coor_X_Max, Y_Linea - 10))
                g.DrawString(Convert.ToString(Math.Round(Len_X_Edificio, 1) & " m"), Letra_18, Brushes.Black, New PointF((Coor_X_Min + Coor_X_Max) / 2, Y_Linea - 20))

                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2, 0), New PointF(W_Medida_Y / 2, Coor_Y_Max))
                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2 + 10, 0), New PointF(W_Medida_Y / 2 - 10, 0))
                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2 + 10, Coor_Y_Max), New PointF(W_Medida_Y / 2 - 10, Coor_Y_Max))
                g.DrawString(Convert.ToString(Math.Round(Len_Y_Edificio, 1) & " m"), Letra_18, Brushes.Black, New PointF(W_Medida_Y / 2, Coor_Y_Max / 2))

            Next

            Dim Uniques_Tw As List(Of String) = List_tw.Distinct().ToList()
            H_Leyenda = Coor_Y_Max * 1.1 + 50

            For i = 0 To Uniques_Tw.Count - 1
                Dim x_1 As Single = W_Leyenda / 4 + (i + 1) * (Figura_Tw.Width / 2 - (60 * Uniques_Tw.Count) / 2) / (Uniques_Tw.Count + 1) + i * 60
                Dim y_1 As Single = H_Leyenda
                Dim Colors As Brush

                If Uniques_Tw(i) = "0.20" Then
                    Colors = Brushes.Green
                ElseIf Uniques_Tw(i) = "0.15" Then
                    Colors = Brushes.Blue
                ElseIf Uniques_Tw(i) = "0.12" Then
                    Colors = Brushes.Magenta
                ElseIf Uniques_Tw(i) = "0.10" Then
                    Colors = Brushes.SkyBlue
                ElseIf Uniques_Tw(i) = "0.25" Then
                    Colors = Brushes.OrangeRed
                Else
                    Colors = Brushes.Black
                End If

                g.FillRectangle(Colors, x_1, y_1, 25, 25)
                g.DrawString(Convert.ToString("Tw = " + Uniques_Tw(i) + " m"), Letra_16, Brushes.Black, New PointF(x_1 + 25, y_1))
            Next
            g.Dispose()

        End Using
        Figura_Tw.Image = bmp


        Figura_Protagonicos.Refresh()
        Dim bmp_mp As New Bitmap(Figura_Protagonicos.Width, Figura_Protagonicos.Height)

        Using g As Graphics = Graphics.FromImage(bmp_mp)
            g.Clear(Color.White)

            Dim list_tw As New List(Of String)
            Dim list_colors As New List(Of Brush)

            Dim Coor_X_Min = 0.95 * CooX_Grafico_Final + Coor_X_Edificio * F_escala
            Dim Coor_X_Max = 0.95 * CooX_Grafico_Final + Len_X_Edificio * F_escala

            Dim Coor_Y_Min = 0
            Dim Coor_Y_Max = Coor_Y_Edificio * F_escala

            Dim colorrgb_Pr_X As Color = ColorTranslator.FromHtml("#1874cd")
            Dim colorrgb_Pr_Y As Color = ColorTranslator.FromHtml("#fc4e07")

            For Each rectangulo In Rectangulos
                Dim CoorX_Real As Single = rectangulo.CoorX - Coor_X_Edificio
                Dim CoorY_Real As Single = Coor_Y_Edificio - (rectangulo.CoorY - MinCoorY)

                Dim x_Centro As Single = 0.95 * CooX_Grafico_Final + CoorX_Real * F_escala
                Dim x As Single = 0.95 * CooX_Grafico_Final + (CoorX_Real - rectangulo.Largo / 2) * F_escala

                Dim y_Centro As Single = CoorY_Real * F_escala
                Dim y As Single = (CoorY_Real - rectangulo.Espesor / 2) * F_escala

                Dim pencil As Pen
                Dim colors As Brush

                If rectangulo.Tipo_M = eNumeradores.eTipoMuro.Protagonico Then
                    If rectangulo.Direccion = eNumeradores.eDireccion.X Then

                        Dim pen As New Pen(Color.FromArgb(colorrgb_Pr_X.R, colorrgb_Pr_X.G, colorrgb_Pr_X.B))
                        pencil = pen

                        Dim col As New SolidBrush(Color.FromArgb(colorrgb_Pr_X.R, colorrgb_Pr_X.G, colorrgb_Pr_X.B))
                        colors = col

                    Else

                        Dim pen As New Pen(Color.FromArgb(colorrgb_Pr_Y.R, colorrgb_Pr_Y.G, colorrgb_Pr_Y.B))
                        pencil = pen

                        Dim col As New SolidBrush(Color.FromArgb(colorrgb_Pr_Y.R, colorrgb_Pr_Y.G, colorrgb_Pr_Y.B))
                        colors = col

                    End If
                Else
                    pencil = New Pen(Color.Silver)
                    colors = Brushes.Silver
                End If

                g.FillRectangle(colors, x, y, rectangulo.Largo * F_escala, rectangulo.Espesor * F_escala)
                g.DrawRectangle(pencil, x, y, rectangulo.Largo * F_escala, rectangulo.Espesor * F_escala)

                g.DrawString(rectangulo.Name, Letra_12, Brushes.Black, New PointF(x_Centro, y_Centro))

                Dim Y_Linea As Single = Coor_Y_Max * 1.1
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Min, Y_Linea), New PointF(Coor_X_Max, Y_Linea))
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Min, Y_Linea + 10), New PointF(Coor_X_Min, Y_Linea - 10))
                g.DrawLine(Pen_Black_Line, New PointF(Coor_X_Max, Y_Linea + 10), New PointF(Coor_X_Max, Y_Linea - 10))
                g.DrawString(Convert.ToString(Math.Round(Len_X_Edificio, 1) & " m"), Letra_18, Brushes.Black, New PointF((Coor_X_Min + Coor_X_Max) / 2, Y_Linea - 20))

                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2, 0), New PointF(W_Medida_Y / 2, Coor_Y_Max))
                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2 + 10, 0), New PointF(W_Medida_Y / 2 - 10, 0))
                g.DrawLine(Pen_Black_Line, New PointF(W_Medida_Y / 2 + 10, Coor_Y_Max), New PointF(W_Medida_Y / 2 - 10, Coor_Y_Max))
                g.DrawString(Convert.ToString(Math.Round(Len_Y_Edificio, 1) & " m"), Letra_18, Brushes.Black, New PointF(W_Medida_Y / 2, Coor_Y_Max / 2))

            Next

            Dim Uniques_Tw As List(Of String) = list_tw.Distinct().ToList()
            H_Leyenda = Coor_Y_Max * 1.1 + 50

            Dim pen_PrX As New Pen(Color.FromArgb(colorrgb_Pr_X.R, colorrgb_Pr_X.G, colorrgb_Pr_X.B))
            Dim pen_PrY As New Pen(Color.FromArgb(colorrgb_Pr_Y.R, colorrgb_Pr_Y.G, colorrgb_Pr_Y.B))
            Dim colB_PrX As New SolidBrush(Color.FromArgb(colorrgb_Pr_X.R, colorrgb_Pr_X.G, colorrgb_Pr_X.B))
            Dim colB_PrY As New SolidBrush(Color.FromArgb(colorrgb_Pr_Y.R, colorrgb_Pr_Y.G, colorrgb_Pr_Y.B))

            Dim Texto_1 As String = "Muros Protagónicos Dir. Longitudinal (X)"
            Dim Texto_2 As String = "Muros Protagónicos Dir. Longitudinal (Y)"
            Dim Texto_3 As String = "Muros"
            Dim AnchoText_Total As Single = g.MeasureString(Texto_1, Letra_16).Width + g.MeasureString(Texto_2, Letra_16).Width + g.MeasureString(Texto_3, Letra_16).Width + 70
            Dim AltoTest As Single = g.MeasureString(Texto_1, Letra_16).Height

            Dim x_1 As Single = (W_Leyenda - AnchoText_Total) / 2
            Dim y_1 As Single = H_Leyenda
            Dim y_1_T As Single = H_Leyenda + (25 - AltoTest) / 2

            g.FillRectangle(colB_PrX, x_1, y_1, 25, 25)
            g.DrawString(Texto_1, Letra_16, Brushes.Black, New PointF(x_1 + 25, y_1_T))
            Dim AnchoText As Single = g.MeasureString(Texto_1, Letra_16).Width

            x_1 = x_1 + AnchoText + 35
            g.FillRectangle(colB_PrY, x_1, y_1, 25, 25)
            g.DrawString(Texto_2, Letra_16, Brushes.Black, New PointF(x_1 + 25, y_1_T))
            AnchoText = g.MeasureString(Texto_2, Letra_16).Width

            x_1 = x_1 + AnchoText + 35
            g.FillRectangle(Brushes.Silver, x_1, y_1, 25, 25)
            g.DrawString("Muros", Letra_16, Brushes.Black, New PointF(x_1 + 25, y_1_T))

            g.Dispose()

        End Using
        Figura_Protagonicos.Image = bmp_mp


    End Sub

    Private Sub Form_06_PagMuros_Resize(sender As Object, e As EventArgs) Handles MyBase.Resize

        If proyecto.Elementos.Muros.Lista_Muros.Count > 0 Then
            'DibujarRectangulos(Figura_Muros_Tw, Figura_Muros_Protagonicos)
            AjustarGroupBoxesEnTabPage()
        End If

    End Sub

    Private Sub ImportarDatosEtabsToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ImportarDatosEtabsToolStripMenuItem.Click

        Dim ofd As New OpenFileDialog With {
        .Title = "Seleccionar archivo Excel",
        .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*.xlsx",
        .Multiselect = False
    }

        If ofd.ShowDialog() = DialogResult.OK Then

            Dim path As String = ofd.FileName

            Dim okDiseno = Form_02_PagColumnas.Importar_Datos_de_Excel(path, Tabla_Diseño_Flexo, "Diseño", "Pier")
            Dim okSecciones = Form_02_PagColumnas.Importar_Datos_de_Excel(path, Tabla_secciones, "Secciones", "Pier")
            Dim okFuerzas = Form_02_PagColumnas.Importar_Datos_de_Excel(path, Tabla_Fuerzas, "Fuerzas", "Pier")

            ' Activar banderas
            proyecto.Elementos.Muros.Info_Diseño = True
            proyecto.Elementos.Muros.Info_Secciones = True
            proyecto.Elementos.Muros.Info_Fuerzas = True

            ' --- Construir mensaje final ---
            Dim mensaje As String = "Resultado de la importación:" & vbCrLf & vbCrLf

            mensaje &= $"Diseño........... {If(okDiseno, "✔ Importado", "✘ No encontrado")}" & vbCrLf
            mensaje &= $"Secciones....... {If(okSecciones, "✔ Importado", "✘ No encontrado")}" & vbCrLf
            mensaje &= $"Fuerzas.......... {If(okFuerzas, "✔ Importado", "✘ No encontrado")}" & vbCrLf

            ' --- Mostrar mensaje ---
            If okDiseno AndAlso okSecciones AndAlso okFuerzas Then
                MsgBox(mensaje, MsgBoxStyle.Information, "Importación exitosa")
            Else
                MsgBox(mensaje, MsgBoxStyle.Exclamation, "Importación incompleta")
            End If

        End If

    End Sub
End Class


Public Class Key
    Public Property Piso As String
    Public Property Label As String
    Public Property Combinacion As String

    Public Sub New(piso As String, label As String, combinacion As String)
        Me.Piso = piso
        Me.Label = label
        Me.Combinacion = combinacion
    End Sub

    Public Overrides Function Equals(obj As Object) As Boolean
        Dim other As Key = TryCast(obj, Key)
        If other Is Nothing Then
            Return False
        End If
        Return Me.Piso = other.Piso AndAlso Me.Label = other.Label AndAlso Me.Combinacion = other.Combinacion
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return Piso.GetHashCode() Xor Label.GetHashCode() Xor Combinacion.GetHashCode()
    End Function
End Class
