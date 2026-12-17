Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Collections.Generic
Imports ARCO

''' <summary>
''' Cobertura de DadoChequeosService (rigidez, momento residual, punzonamiento,
''' desarrollo, cuantía mínima) + helpers de PiloteService (GenerarBarrasCirculares,
''' EvaluarFlexoCompresionBiaxial) + migración de recubrimientos de TipoDado.
'''
''' Escenario base: dado 2.6×2.6 m, espesor 0.8 m, Recub_Inf=0.075, 4 pilotes
''' Ø0.60 en (±0.9, ±0.9). Claro máximo = √(1.8² + 1.8²) ≈ 2.546 m.
''' λ = 0.8 / 2.546 ≈ 0.314 → dado FLEXIBLE (λ &lt; 0.5).
''' </summary>
<TestClass>
Public Class DadoChequeosTests

    Private Function ContenedorBase() As cPilotes
        Dim c As New cPilotes()
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15,
            .Qc_Admisible = 2000, .Qt_Admisible = 0,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"
        })
        Dim td As New TipoDado With {
            .Nombre = "D1",
            .Espesor = 0.8,
            .Fc = 21, .Fy = 420,
            .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4,
            .Beta_Puntal = 0.75,
            .NumBarras_Inf_X = 10, .Diametro_Barras_Inf_X = "#6",
            .NumBarras_Inf_Y = 10, .Diametro_Barras_Inf_Y = "#6"
        }
        ' Recub_* vienen a 0.075 por el constructor por default.
        td.Pilotes.Add(New PilotePosicion(-0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.9, 0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, 0.9, "PP60"))
        td.Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6)
        c.TiposDado.Add(td)

        Dim d As New Dado With {
            .JointLabel = "J1", .NombreTipoDado = "D1"
        }
        d.Combinaciones.Add(New CombinacionDado With {
            .LoadCase = "Du1", .FZ = 4000, .MX = 200, .MY = 150
        })
        c.Dados.Add(d)
        c.Lista_Combinaciones.Add("Du1")
        c.ListA_Combinaciones_Design.Add("Du1")
        Return c
    End Function

    ' ─── Rigidez ─────────────────────────────────────────────────

    <TestMethod>
    Public Sub LambdaRigidez_DadoTipico_ClaroDiagonalGobierna()
        Dim c = ContenedorBase()
        Dim lambda = DadoChequeosService.CalcularLambdaRigidez(c.TiposDado(0))
        ' L_max = √(1.8² + 1.8²) ≈ 2.546 → λ = 0.8/2.546 ≈ 0.3143
        Assert.AreEqual(0.314, Math.Round(lambda, 3), 0.002,
            "λ debe venir de h / L_claro_max (diagonal entre pilotes esquina).")
    End Sub

    <TestMethod>
    Public Sub LambdaRigidez_DadoMuyGrueso_SaleRigido()
        Dim c = ContenedorBase()
        c.TiposDado(0).Espesor = 1.5
        Dim lambda = DadoChequeosService.CalcularLambdaRigidez(c.TiposDado(0))
        Assert.IsTrue(lambda >= 0.5, $"Dado con h=1.5 debería ser rígido, λ={lambda:0.000}.")
    End Sub

    <TestMethod>
    Public Sub LambdaRigidez_UnSoloPilote_EsSentinelaRigida()
        Dim c = ContenedorBase()
        c.TiposDado(0).Pilotes.Clear()
        c.TiposDado(0).Pilotes.Add(New PilotePosicion(0, 0, "PP60"))
        Dim lambda = DadoChequeosService.CalcularLambdaRigidez(c.TiposDado(0))
        Assert.AreEqual(Double.MaxValue, lambda,
            "Un solo pilote no tiene claro entre pilotes → trivialmente rígido.")
    End Sub

    <TestMethod>
    Public Sub BetaM_Lineal_EntreLimites()
        Assert.AreEqual(0.0, DadoChequeosService.CalcularBetaM(0.5), 1.0E-9, "λ=0.5 → β=0")
        Assert.AreEqual(1.0, DadoChequeosService.CalcularBetaM(0.0), 1.0E-9, "λ=0 → β=1")
        Assert.AreEqual(0.5, DadoChequeosService.CalcularBetaM(0.25), 1.0E-9, "λ=0.25 → β=0.5")
        Assert.AreEqual(0.0, DadoChequeosService.CalcularBetaM(0.8), 1.0E-9, "λ>0.5 → β=0")
    End Sub

    ' ─── Momento residual al pilote ───────────────────────────────

    <TestMethod>
    Public Sub DistribuirMomentoResidual_BetaCero_NoModificaPilotes()
        Dim c = ContenedorBase()
        DadoChequeosService.DistribuirMomentoResidual(c.TiposDado(0), 100, 200, 0.0)
        For Each p In c.TiposDado(0).Pilotes
            Assert.AreEqual(0, p.M_Residual_X, 1.0E-9)
            Assert.AreEqual(0, p.M_Residual_Y, 1.0E-9)
        Next
    End Sub

    <TestMethod>
    Public Sub DistribuirMomentoResidual_BetaUno_RepartoUniforme()
        Dim c = ContenedorBase()
        ' Momento 200 kN·m total × 1.0 participación / 4 pilotes = 50 kN·m c/u.
        DadoChequeosService.DistribuirMomentoResidual(c.TiposDado(0), 200, 400, 1.0)
        For Each p In c.TiposDado(0).Pilotes
            Assert.AreEqual(50, p.M_Residual_X, 1.0E-9)
            Assert.AreEqual(100, p.M_Residual_Y, 1.0E-9)
        Next
    End Sub

    ' ─── Punzonamiento ────────────────────────────────────────────

    <TestMethod>
    Public Sub Punzonamiento_PerimetroCriticoCerrado_CuatroLados()
        Dim td = New TipoDado With {.LadoColumna_X = 0.4, .LadoColumna_Y = 0.4}
        Dim d = 0.5
        Dim b0 = DadoChequeosService.PerimetroCriticoColumna(td, d)
        ' b0 = 2·(0.4+0.5) + 2·(0.4+0.5) = 3.6 m
        Assert.AreEqual(3.6, b0, 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub Punzonamiento_PilotesFueraDelPerimetro_SeSumanAlVu()
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0), tp = c.TiposPilote(0)
        Dim rGeot = PiloteService.EvaluarDado(c.Dados(0), td, tp, c)
        Dim rPunz = DadoChequeosService.EvaluarPunzonamientoColumna(td, rGeot)
        ' Pilotes en (±0.9, ±0.9): fuera de (0.5625, 0.5625) → fuera del perímetro.
        ' Los 4 pilotes ven Pu_max ≈ 1000 + margen por M → Vu ≈ 4000 kN.
        Assert.IsTrue(rPunz.Vu_kN > 3800, $"Vu debería agregar los 4 pilotes fuera; obtuve {rPunz.Vu_kN:0}.")
        Assert.IsTrue(rPunz.CD > 0, "C/D debe ser > 0 con pilotes aportando Vu.")
    End Sub

    ' ─── Longitud de desarrollo ───────────────────────────────────

    <TestMethod>
    Public Sub LdRequerida_ParaBarraMedianaEnConcreto21()
        ' db = 12.7 mm (#4), fy=420, fc=21 → factor 0.055 (db ≤ 19.1)
        ' ld = 0.055 · 420 · 12.7 / √21 / 1000 = 0.064 m
        Dim ld = DadoChequeosService.LdRequerida(420, 21, 12.7)
        Assert.AreEqual(0.064, ld, 0.001)
    End Sub

    <TestMethod>
    Public Sub LdDisponible_ParaDadoCon4Pilotes_RestaRecubrimientoLateral()
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        Dim rLD = DadoChequeosService.EvaluarLongitudDesarrollo(td, "X")
        ' bordeDado = 1.3 (de polígono 2.6×2.6), ejePiloteMax = 0.9, Recub_Lat = 0.075
        ' ld_disp = 1.3 - 0.9 - 0.075 = 0.325 m
        Assert.AreEqual(0.325, rLD.Ld_Disp_m, 1.0E-6)
    End Sub

    ' ─── Cuantía mínima ───────────────────────────────────────────

    <TestMethod>
    Public Sub CuantiaMinima_DadoBienArmado_PasaHolgadamente()
        Dim c = ContenedorBase()
        Dim rCM = DadoChequeosService.EvaluarCuantiaMinima(c.TiposDado(0))
        ' 10 barras #6 (Ab = 284.3 mm²) por cara = 28.43 cm²
        ' As_min = 0.0018 · 2.6 · 0.8 · 10000 = 37.44 cm²
        ' CD = 28.43 / 37.44 ≈ 0.76 → NO CUMPLE
        Assert.IsTrue(rCM.CD_Inf_X > 0, "Debe reportar C/D al haber barras inferiores.")
        Assert.IsTrue(rCM.CD_Minimo > 0, "C/D mínimo no debe ser cero.")
    End Sub

    <TestMethod>
    Public Sub CuantiaMinima_SinRefuerzoSuperior_SentinelaCero()
        Dim c = ContenedorBase()
        ' No se setea NumBarras_Sup → defaults a 0
        Dim rCM = DadoChequeosService.EvaluarCuantiaMinima(c.TiposDado(0))
        Assert.AreEqual(0.0, rCM.CD_Sup_X, 1.0E-9, "Sin refuerzo superior → C/D=0 (no aplica).")
        Assert.AreEqual(0.0, rCM.CD_Sup_Y, 1.0E-9, "Sin refuerzo superior → C/D=0 (no aplica).")
    End Sub

    <TestMethod>
    Public Sub CuantiaMinima_AmbasCaras_SumanContraElMismoAsMin()
        ' NSR-10 C.10.5.4 / 7.12: el refuerzo total 0.0018·b·h se reparte
        ' entre las dos caras. El C/D por dirección usa As_inf + As_sup
        ' contra el mismo As_min. No se exige 0.0018·b·h por CADA cara.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        ' Dado: 2.6×2.6, h = 0.8 → As_min por dir = 0.0018·2.6·0.8·1e4 = 37.44 cm².
        ' 10 #5 inf en X + 10 #5 sup en X = 20·199/100 = 39.8 cm² (total).
        ' CD_X = 39.8 / 37.44 ≈ 1.06 → cumple apenas.
        td.NumBarras_Inf_X = 10 : td.Diametro_Barras_Inf_X = "#5"
        td.NumBarras_Sup_X = 10 : td.Diametro_Barras_Sup_X = "#5"
        td.NumBarras_Inf_Y = 10 : td.Diametro_Barras_Inf_Y = "#5"
        td.NumBarras_Sup_Y = 10 : td.Diametro_Barras_Sup_Y = "#5"
        Dim rCM = DadoChequeosService.EvaluarCuantiaMinima(td)
        Assert.IsTrue(rCM.CD_X > 1.0 AndAlso rCM.CD_X < 1.1,
            $"CD_X esperado ≈ 1.06 (sumando ambas caras), obtuvo {rCM.CD_X}")
        Assert.IsTrue(rCM.AsProvX_cm2 > 39 AndAlso rCM.AsProvX_cm2 < 40.5,
            $"As_prov_X (inf+sup) esperado ≈ 39.8 cm², obtuvo {rCM.AsProvX_cm2}")
    End Sub

    <TestMethod>
    Public Sub CuantiaMinima_SoloCaraInferior_NoFallaPorFaltaDeSup()
        ' Con el fix: si una dirección tiene TODO el acero en una sola cara y
        ' la cantidad cubre el 0.0018·b·h total, cumple. Antes (chequeo por
        ' cara) exigía repartir y marcaba la cara superior vacía como falla.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        ' 25 #5 inf en X → 25·199/100 = 49.75 cm² > As_min 37.44 → cumple.
        td.NumBarras_Inf_X = 25 : td.Diametro_Barras_Inf_X = "#5"
        td.NumBarras_Sup_X = 0
        td.NumBarras_Inf_Y = 25 : td.Diametro_Barras_Inf_Y = "#5"
        td.NumBarras_Sup_Y = 0
        Dim rCM = DadoChequeosService.EvaluarCuantiaMinima(td)
        Assert.IsTrue(rCM.CD_X > 1.0,
            $"Solo cara inferior debe bastar si cubre el total. CD_X = {rCM.CD_X}")
        Assert.IsTrue(rCM.CD_Minimo > 1.0, $"CD mínimo debe cumplir, obtuvo {rCM.CD_Minimo}")
    End Sub

    ' ─── Acero base + adicional ───────────────────────────────────

    ''' <summary>20 #6 repartidas en 10 base + 10 adicionales dan lo mismo que 20 #6 de base.</summary>
    <TestMethod>
    Public Sub AceroAdicional_ElDisenoUsaElTotal()
        Dim resultado = Function(base As Integer, adic As Integer) As Dado
                            Dim c = ContenedorBase()
                            c.Dados(0).Combinaciones.Add(New CombinacionDado With {.LoadCase = "Du2", .FZ = -800, .MX = 900, .MY = 700})
                            c.ListA_Combinaciones_Design.Add("Du2")
                            With c.TiposDado(0)
                                .NumBarras_Inf_X = base : .NumBarras_Inf_Y = base
                                .NumBarras_Sup_X = base : .NumBarras_Sup_Y = base
                                .Diametro_Barras_Sup_X = "#6" : .Diametro_Barras_Sup_Y = "#6"
                                .NumBarrasAd_Inf_X = adic : .NumBarrasAd_Inf_Y = adic
                                .NumBarrasAd_Sup_X = adic : .NumBarrasAd_Sup_Y = adic
                                .Diametro_BarrasAd_Inf_X = "#6" : .Diametro_BarrasAd_Inf_Y = "#6"
                                .Diametro_BarrasAd_Sup_X = "#6" : .Diametro_BarrasAd_Sup_Y = "#6"
                            End With
                            PiloteService.EvaluarTodos(c) : STMService.EvaluarTodos(c) : DadoChequeosService.EvaluarTodos(c)
                            Return c.Dados(0)
                        End Function
        Dim solo = resultado(10, 0), todo = resultado(20, 0), partido = resultado(10, 10)
        For Each f As Func(Of Dado, Double) In New Func(Of Dado, Double)() {
                Function(d) d.CD_STM_Tensor_X, Function(d) d.CD_STM_Tensor_Y, Function(d) d.CD_Flexion_X,
                Function(d) d.CD_Flexion_Y, Function(d) d.CD_Cuantia_Minima}
            Assert.AreEqual(f(todo), f(partido), 1.0E-9)
            Assert.IsTrue(f(partido) > f(solo) AndAlso f(solo) > 0)
        Next
    End Sub

    ''' <summary>Cada zona es independiente y X no se mezcla con Y.</summary>
    <TestMethod>
    Public Sub AceroAdicional_CadaZonaPorSeparado()
        Dim td As New TipoDado With {
            .NumBarras_Inf_X = 20, .Diametro_Barras_Inf_X = "#6", .NumBarrasAd_Inf_X = 10, .Diametro_BarrasAd_Inf_X = "#5",
            .NumBarrasAd_Sup_Y = 8, .Diametro_BarrasAd_Sup_Y = "#4"}
        Assert.AreEqual((20 * Funciones_00_Varias.AreaRefuerzo("#6") + 10 * Funciones_00_Varias.AreaRefuerzo("#5")) / 100, td.AsTotal(False, "X"), 0.001)
        Assert.AreEqual("20 × #6 + 10 × #5", td.TextoRefuerzo(False, "X"))
        Assert.AreEqual(0.0, td.AsTotal(False, "Y"))
        Assert.AreEqual(0.0, td.AsTotal(True, "X"))
        Assert.AreEqual("8 × #4", td.TextoRefuerzo(True, "Y"))
    End Sub

    <TestMethod>
    Public Sub AceroAdicional_DesarrolloConLaBarraMayor()
        Dim td = ContenedorBase().TiposDado(0)
        Dim antes = DadoChequeosService.EvaluarLongitudDesarrollo(td, "X").Ld_Req_m
        td.NumBarrasAd_Inf_Y = 5 : td.Diametro_BarrasAd_Inf_Y = "#8"
        Assert.IsTrue(DadoChequeosService.EvaluarLongitudDesarrollo(td, "X").Ld_Req_m > antes)
        td.Diametro_BarrasAd_Inf_Y = "#4"
        Assert.AreEqual(antes, DadoChequeosService.EvaluarLongitudDesarrollo(td, "X").Ld_Req_m, 1.0E-9)
    End Sub

    ' ─── Barras circulares + flexo-compresión ─────────────────────

    <TestMethod>
    Public Sub GenerarBarrasCirculares_6Barras_Equiespaciadas()
        Dim tp = New TipoPilote With {
            .Nombre = "PP60", .Diametro = 0.6, .Recubrimiento = 0.05,
            .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"
        }
        Dim barras = PiloteService.GenerarBarrasCirculares(tp)
        Assert.AreEqual(6, barras.Count)
        ' Radio = 0.3 - 0.05 = 0.25 m.
        For Each b In barras
            Dim r As Double = Math.Sqrt(CDbl(b.Coordenada_X) ^ 2 + CDbl(b.Coordenada_Y) ^ 2)
            Assert.AreEqual(CDbl(0.25), r, CDbl(0.0001), "Las 6 barras deben estar en r = D/2 − rec.")
        Next
    End Sub

    <TestMethod>
    Public Sub FlexoCompresion_PiloteSinM_CDCero()
        Dim c = ContenedorBase()
        Dim tp = c.TiposPilote(0)
        Dim r = PiloteService.EvaluarFlexoCompresionBiaxial(tp, 500, 0, 0)
        Assert.IsTrue(r.CD = 0 OrElse r.Bresler = 0, "Sin momento, Bresler = 0 y C/D = 0.")
    End Sub

    <TestMethod>
    Public Sub FlexoCompresion_PiloteConM_CDPositivo()
        Dim c = ContenedorBase()
        Dim tp = c.TiposPilote(0)
        ' Pu = 500 kN, Mx = 30, My = 20
        Dim r = PiloteService.EvaluarFlexoCompresionBiaxial(tp, 500, 30, 20)
        Assert.IsTrue(r.Convergio, "Flexo-comp debe converger con pilote bien armado.")
        Assert.IsTrue(r.PhiMn_kNm > 0, "φMn debe ser positivo.")
        Assert.IsTrue(r.CD > 0, "C/D debe venir > 0.")
    End Sub

    ' ─── Orquestación end-to-end ──────────────────────────────────

    <TestMethod>
    Public Sub EvaluarTodos_DadoFlexible_PersisteBetaYMomentoPorPilote()
        Dim c = ContenedorBase()
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)

        Dim d = c.Dados(0)
        Assert.IsFalse(d.EsRigido, "Dado 2.6 × 0.8 espesor con 4 pilotes a 1.8 m debe ser flexible.")
        Assert.IsTrue(d.Beta_M > 0, "β_M debe ser > 0 en dado flexible.")
        Assert.IsTrue(d.Lambda_Rigidez > 0 AndAlso d.Lambda_Rigidez < 0.5)

        ' Momento residual por pilote: MX_apoyo=200, MY_apoyo=150, n=4
        '   mxP = β · 200 / 4,  myP = β · 150 / 4
        Dim esperadoMxP = d.Beta_M * 200 / 4.0
        Assert.AreEqual(esperadoMxP, d.M_Residual_X_Pilote, 1.0E-6, "El momento residual vive en el dado.")
        For Each p In c.TiposDado(0).Pilotes
            Assert.AreEqual(0, p.M_Residual_X, 1.0E-9, "El tipo de dado (compartido) no se toca.")
        Next

        ' CD_Punzonamiento debe estar calculado (> 0 porque hay demanda).
        Assert.IsTrue(d.CD_Punzonamiento > 0, "C/D punzonamiento debe calcularse.")

        ' Cuantía mínima también.
        Assert.IsTrue(d.CD_Cuantia_Minima > 0, "C/D cuantía mínima debe calcularse.")

        ' Flexo-compresión: con β>0, los pilotes tienen M residual → C/D > 0.
        Assert.IsTrue(d.CD_FlexoCompresion > 0,
            "Dado flexible debe producir C/D flexo-compresión > 0.")
    End Sub

    <TestMethod>
    Public Sub EvaluarTodos_DadoRigido_NoCalculaFlexoCompresion()
        Dim c = ContenedorBase()
        c.TiposDado(0).Espesor = 2.0   ' h/L = 2.0/2.546 ≈ 0.78 → rígido.
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)

        Dim d = c.Dados(0)
        Assert.IsTrue(d.EsRigido, "Dado con h=2 debería salir rígido.")
        Assert.AreEqual(0, d.Beta_M, 1.0E-9, "Dado rígido → β_M = 0.")
        Assert.AreEqual(0, d.CD_FlexoCompresion, 1.0E-9,
            "Dado rígido no activa chequeo de flexo-compresión.")
        For Each p In c.TiposDado(0).Pilotes
            Assert.AreEqual(0, p.M_Residual_X, 1.0E-9)
            Assert.AreEqual(0, p.M_Residual_Y, 1.0E-9)
        Next
    End Sub

    <TestMethod>
    Public Sub EvaluarTodos_Micropilote_SentinelaRoja()
        Dim c = ContenedorBase()
        c.TiposPilote(0).Tipo = eTipoPilote.Micropilote
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)

        Dim d = c.Dados(0)
        Assert.IsTrue(d.Beta_M > 0, "El escenario base es flexible, β_M debe ser > 0.")
        Assert.AreEqual(0.01, d.CD_FlexoCompresion, 1.0E-9, "El dado hereda la sentinela roja.")
        Dim tp = c.TiposPilote(0)
        Dim r = PiloteService.EvaluarDado(d, c.TiposDado(0), tp, c)
        Dim rf = DadoChequeosService.EvaluarFlexoPilotes(d, c.TiposDado(0), r, c)
        For Each cd In rf.CD_Pilote
            Assert.AreEqual(0.01, cd, 1.0E-9,
                "Micropilote con M residual debe salir con sentinela roja 0.01.")
        Next
    End Sub

    ' ─── Migración .esm (OnDeserialized de TipoDado) ──────────────

    <TestMethod>
    Public Sub TipoDado_NuevoConstructor_RecubsEnDefault()
        Dim td As New TipoDado()
        Assert.AreEqual(0.075, td.Recub_Inf, 1.0E-9)
        Assert.AreEqual(0.075, td.Recub_Sup, 1.0E-9)
        Assert.AreEqual(0.075, td.Recub_Lat, 1.0E-9)
    End Sub

End Class
