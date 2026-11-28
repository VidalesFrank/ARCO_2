Namespace LaboratorioEB

    ''' <summary>Lo que el laboratorio necesita de un muro real, ya convertido (solo lectura).</summary>
    Public Class MuroProyectoLab
        Public Etiqueta As String
        Public Direccion As eNumeradores.eDireccion
        Public Muro As MuroLab
        Public Secciones As New List(Of SeccionMuroLab)      ' una por nivel; Nothing en la cubierta
        Public Pu As Double()                                 ' kN, compresión +; NaN = sin dato
        Public CArco As Double()                              ' c gobernante que ARCO guardó (Bot), NaN = sin dato
        Public ClimArco As Double()                           ' C_Limite de ARCO por sección (con el lw de cada una)
        Public ComboC As String()
        Public DeltaU As Double = Double.NaN                  ' m, D_Techo_X/Y tal como lo escribió el usuario
        Public DuAmplificado As Boolean
        Public DerivaMinima As Double = 0.007
        Public FactorCLim As Double = 0.9
        Public MuBase As Double = Double.NaN, VuBase As Double = Double.NaN
        Public Pisos As String()                              ' nombre ETABS de cada sección (abajo → arriba)
        Public Alturas As Double()                            ' alto de cada sección [m]
        Public Avisos As New List(Of String)

        Public ReadOnly Property Evaluable As Boolean
            Get
                Return Muro IsNot Nothing AndAlso Muro.Validar().Count = 0 AndAlso Pu IsNot Nothing AndAlso Not Double.IsNaN(Pu(0))
            End Get
        End Property
    End Class

    ''' <summary>
    ''' Convierte un Muro de ARCO en el modelo del laboratorio sin modificarlo:
    ''' · nivel i = sección i (por Coor_Z_Bot) y una cubierta arriba; z desde la base del muro;
    ''' · sección = tw/Lw de planos, f'c, fy y el refuerzo del DI de la sección inferior
    '''   (MuroService.RefuerzoParaDI, malla incluida);
    ''' · Pu = el Pu gobernante del c de ARCO (MuroCService.CalcularC_SeccionPorDireccion:
    '''   solo combinaciones de sismo en la dirección del muro, sección inferior);
    ''' · δu = D_Techo_X/Y; los desplazamientos de piso no existen en ARCO → NaN (D y E quedan
    '''   no evaluables, no se inventan).
    ''' </summary>
    Public NotInheritable Class MuroLabFactory
        Private Sub New()
        End Sub

        ''' <summary>Muros con al menos una sección con refuerzo y altura definida.</summary>
        Public Shared Function Candidatos(muros As cMuros) As List(Of Muro)
            If muros Is Nothing OrElse muros.Lista_Muros Is Nothing Then Return New List(Of Muro)
            Return muros.Lista_Muros.Where(Function(m) m IsNot Nothing AndAlso m.Lista_Secciones IsNot Nothing AndAlso
                                               m.Lista_Secciones.Any(Function(s) TieneRefuerzo(s))).
                                     OrderBy(Function(m) m.Label).ToList()
        End Function

        Public Shared Function TieneRefuerzo(s As SeccionMuro) As Boolean
            If s Is Nothing Then Return False
            Try
                Dim r = MuroService.RefuerzoParaDI(s, False)
                Return r IsNot Nothing AndAlso r.Count > 0
            Catch
                Return False
            End Try
        End Function

        Public Shared Function Crear(m As Muro, muros As cMuros, nde As eNumeradores.eDisipasion) As MuroProyectoLab
            Dim r As New MuroProyectoLab With {.Etiqueta = If(m.Label, m.Name), .Direccion = m.Direccion}
            Dim secs = m.Lista_Secciones.Where(Function(s) s IsNot Nothing).OrderBy(Function(s) s.Coor_Z_Bot).ToList()
            If secs.Count = 0 Then r.Avisos.Add("El muro no tiene secciones.") : Return r
            If secs.Count < 2 Then r.Avisos.Add("Muro de un solo piso: los métodos por altura tienen poco sentido.")
            r.Direccion = secs(0).Direccion_Muro
            Dim z0 = secs(0).Coor_Z_Bot
            Dim zTop = secs.Max(Function(s) s.Coor_Z_Top)
            Dim n = secs.Count + 1
            ReDim r.Pu(n - 1) : ReDim r.CArco(n - 1) : ReDim r.ClimArco(n - 1) : ReDim r.ComboC(n - 1)
            r.Pisos = secs.Select(Function(s) If(s.Piso, "")).ToArray()
            r.Alturas = secs.Select(Function(s) CDbl(s.Coor_Z_Top - s.Coor_Z_Bot)).ToArray()

            r.DeltaU = If(r.Direccion = eNumeradores.eDireccion.Y, muros.D_Techo_Y, muros.D_Techo_X)
            r.DuAmplificado = If(r.Direccion = eNumeradores.eDireccion.Y, muros.Opt_DuY_YaAmplificado, muros.Opt_DuX_YaAmplificado)
            If r.DeltaU <= 0 Then r.DeltaU = Double.NaN : r.Avisos.Add($"Sin δu en {r.Direccion} (Opciones de muros): el método A no es evaluable.")
            r.DerivaMinima = If(nde = eNumeradores.eDisipasion.DMO, 0.0035, 0.007)
            r.FactorCLim = If(muros.Opt_Factor_CLim > 0, muros.Opt_Factor_CLim, 0.9)

            Dim ml As New MuroLab With {.Nombre = r.Etiqueta}
            Dim hw = zTop - z0
            For i = 0 To secs.Count - 1
                Dim s = secs(i)
                Dim lw = CDbl(If(s.Lw_Planos > 0, s.Lw_Planos, s.Lw_Model))
                ml.Niveles.Add(New NivelLab With {.Nombre = If(String.IsNullOrEmpty(s.Piso), $"S{i + 1}", s.Piso), .Z = s.Coor_Z_Bot - z0, .Lw = lw, .U = Double.NaN})
                r.Secciones.Add(SeccionDesde(s, r.Avisos))
                r.Pu(i) = Double.NaN : r.CArco(i) = Double.NaN : r.ClimArco(i) = Double.NaN
                Dim cTop As MuroCService.ResultadoC = Nothing, cBot As MuroCService.ResultadoC = Nothing
                Try
                    If MuroCService.CalcularC_SeccionPorDireccion(s, muros, cTop, cBot) AndAlso cBot IsNot Nothing AndAlso Not String.IsNullOrEmpty(cBot.Combo_Gobernante) Then
                        r.Pu(i) = cBot.Pu_Gob : r.CArco(i) = cBot.C_Max : r.ComboC(i) = cBot.Combo_Gobernante
                        If i = 0 Then r.MuBase = cBot.Mu_Gob : r.VuBase = cBot.Vu_Gob
                    End If
                Catch ex As Exception
                    r.Avisos.Add($"{s.Piso}: no se pudo calcular c de ARCO ({ex.Message}).")
                End Try
                Dim hwArco = If(m.Hw > 0, CDbl(m.Hw), hw)          ' el mismo Hw que usa Form_06_00_PagInfoMuros
                If hwArco > 0 AndAlso Not Double.IsNaN(r.DeltaU) Then
                    r.ClimArco(i) = MuroService.EB_C(nde, CSng(r.DeltaU), CSng(hwArco), CSng(lw))
                End If
            Next
            Dim sinPu = Enumerable.Range(0, secs.Count).Where(Function(k) Double.IsNaN(r.Pu(k))).Select(Function(k) ml.Niveles(k).Nombre).ToList()
            If sinPu.Count > 0 Then r.Avisos.Add($"Sin Pu gobernante (sin combinaciones de sismo en {r.Direccion} o sin refuerzo) en: {String.Join(", ", sinPu)}.")
            ' Cubierta
            ml.Niveles.Add(New NivelLab With {.Nombre = "Cubierta", .Z = hw, .Lw = ml.Niveles.Last().Lw, .U = r.DeltaU})
            r.Secciones.Add(Nothing)
            r.Pu(n - 1) = Double.NaN : r.CArco(n - 1) = Double.NaN : r.ClimArco(n - 1) = Double.NaN
            r.Muro = ml
            If m.Hw > 0 AndAlso Math.Abs(m.Hw - hw) > 0.05 Then r.Avisos.Add($"Muro.Hw = {m.Hw:F2} m y la altura por secciones = {hw:F2} m no coinciden.")
            r.Avisos.AddRange(ml.Validar())
            Return r
        End Function

        Private Shared Function SeccionDesde(s As SeccionMuro, avisos As List(Of String)) As SeccionMuroLab
            Dim lab As New SeccionMuroLab With {
                .Tw = If(s.tw_Planos > 0, s.tw_Planos, s.tw_Model), .Lw = If(s.Lw_Planos > 0, s.Lw_Planos, s.Lw_Model),
                .Fc = s.fc, .Fy = If(s.fy > 0, s.fy, 420), .Rec = 0.04}
            Try
                Dim barras = MuroService.RefuerzoParaDI(s, False)
                If barras IsNot Nothing Then lab.Barras.AddRange(barras)
            Catch ex As Exception
                avisos.Add($"{s.Piso}: refuerzo no disponible ({ex.Message}).")
            End Try
            Return lab
        End Function

        ''' <summary>Aplica el muro real a un evaluador (mismo motor que el muro de referencia).</summary>
        Public Shared Function Evaluador(r As MuroProyectoLab) As EvaluadorLabEB
            Return New EvaluadorLabEB(r.Muro, r.Secciones.FirstOrDefault(Function(x) x IsNot Nothing)) With {
                .SeccionesNivel = r.Secciones, .PuNiveles = r.Pu, .MuBase = r.MuBase, .VuBase = r.VuBase,
                .OrigenPu = "Pu por nivel = Pu gobernante del c de ARCO (combinaciones de sismo en la dirección del muro, sección inferior de cada piso)."}
        End Function
    End Class

End Namespace
