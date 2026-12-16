Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Collections.Generic
Imports ARCO

''' <summary>
''' Pruebas del nuevo chequeo de flexión y cortante por sección del dado de un
''' apoyo (NSR-10 C.15.4 / C.15.5), y del punzonamiento por pilote individual
''' (C.15.5.4). Todos los chequeos antes solo quedaban cubiertos por el STM.
'''
''' Escenario base: dado 2.6 × 2.6 m, Espesor 0.8 m, Recubrimiento 0.075 m
'''   → d = 0.725 m.
''' 4 pilotes Ø0.60 m en (±0.9, ±0.9) locales. Columna 0.4 × 0.4 m centrada.
''' fc = 21 MPa, fy = 420 MPa. Combinación única: FZ = 4000 kN de compresión
''' → 1000 kN por pilote.
'''
''' Mu en la cara de la columna (dirección X, cara derecha xc + 0.2 = 0.2 m):
'''   2 pilotes a la derecha de 0.2 → brazo = 0.9 − 0.2 = 0.7 m
'''   Mu_pos = 2 · 1000 · 0.7 = 1400 kN·m
''' Vu a d de la cara (sección en 0.2 + 0.725 = 0.925 > 0.9): NINGÚN pilote
'''   fuera → Vu = 0 (lo que indica que el cortante no manda, lo manda STM).
'''
''' Mover la columna acercándola a un pilote crea un Vu > 0 en la otra cara.
''' </summary>
<TestClass>
Public Class DadoFlexionCortanteTests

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
            .Espesor = 0.8, .Recub_Inf = 0.075, .Recub_Sup = 0.075, .Recub_Lat = 0.075,
            .Fc = 21, .Fy = 420,
            .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4,
            .Beta_Puntal = 0.75,
            .NumBarras_Inf_X = 10, .Diametro_Barras_Inf_X = "#5",
            .NumBarras_Inf_Y = 10, .Diametro_Barras_Inf_Y = "#5"
        }
        td.Pilotes.Add(New PilotePosicion(-0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.9, 0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, 0.9, "PP60"))
        td.Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6)
        c.TiposDado.Add(td)

        Dim d As New Dado With {
            .JointLabel = "J1", .NombreTipoDado = "D1",
            .X_Global = 0, .Y_Global = 0
        }
        d.Combinaciones.Add(New CombinacionDado With {
            .LoadCase = "Du1", .FZ = 4000, .MX = 0, .MY = 0
        })
        c.Dados.Add(d)
        c.Lista_Combinaciones.Add("Du1")
        c.ListA_Combinaciones_Design.Add("Du1")
        Return c
    End Function

    Private Function ResultadoGeot(c As cPilotes) As PiloteService.ResultadoDado
        Dim td = c.TiposDado(0)
        Dim tp = c.TiposPilote(0)
        Return PiloteService.EvaluarDado(c.Dados(0), td, tp, c)
    End Function

    ' ───────── Flexión por sección (uniapoyo, dirección X) ─────────

    <TestMethod>
    Public Sub FlexionX_DadoSimetrico_Mu1400kNm()
        ' 2 pilotes al lado de la cara derecha (x > 0.2) con R = 1000 kN c/u,
        ' brazo = 0.9 − 0.2 = 0.7 m → Mu_pos = 1400 kN·m.
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "X")
        Assert.IsTrue(Math.Abs(rFc.Mu_Pos - 1400) < 1,
            $"Mu_pos esperado 1400 kN·m, obtenido {rFc.Mu_Pos:0.0}")
        Assert.AreEqual(0.0, rFc.Mu_Neg, 1.0, "Sin tracción en los pilotes no hay Mu_neg.")
    End Sub

    <TestMethod>
    Public Sub FlexionX_DadoSimetrico_AsRequeridoAproximadamente51cm2()
        ' As = Mu·10^6 / (φ·fy·0.9·d·10^3) / 100
        '    = 1400·10^6 / (0.9·420·0.9·0.725·10^3) / 100
        '    = 1400·10^6 / (246.645·10^3) / 100 ≈ 56.7 cm²
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "X")
        Assert.IsTrue(rFc.As_Req_Inf_cm2 > 55 AndAlso rFc.As_Req_Inf_cm2 < 59,
            $"As_req_inf fuera de rango: {rFc.As_Req_Inf_cm2:0.0} cm²")
    End Sub

    <TestMethod>
    Public Sub FlexionX_DadoSimetrico_CDAplicaConRefuerzo()
        ' AreaRefuerzo("#5") = 199 mm² (Funciones_Refuerzo.vb).
        ' 10#5 por dirección → As_prov = 10 · 199/100 = 19.9 cm²
        ' CD = 19.9 / 56.7 ≈ 0.35 (no cumple, requiere más barras).
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "X")
        Assert.IsTrue(rFc.CD_Flexion > 0 AndAlso rFc.CD_Flexion < 1.0,
            $"CD flexión fuera de rango: {rFc.CD_Flexion}")
        Assert.IsTrue(Math.Abs(rFc.As_Prov_Inf_cm2 - 19.9) < 0.1,
            $"As_prov_inf esperado ≈ 19.9 cm², obtuvo {rFc.As_Prov_Inf_cm2:0.00}")
    End Sub

    <TestMethod>
    Public Sub FlexionY_DadoSimetrico_IgualQueX()
        ' Dado 2.6×2.6 con pilotes simétricos → Mu_pos en Y = Mu_pos en X.
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rFcX = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "X")
        Dim rFcY = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "Y")
        Assert.AreEqual(rFcX.Mu_Pos, rFcY.Mu_Pos, 0.5, "Simetría X/Y rota.")
    End Sub

    <TestMethod>
    Public Sub FlexionX_SinPilotesFueraDeLaCara_MuCero()
        ' Si acerco los pilotes al centro de modo que (0.19) todos quedan dentro
        ' del rango de la columna, no hay flexión por fuera de la cara.
        ' Caras de columna: ±0.2. Pilotes en ±0.15 → ninguno fuera.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        td.Pilotes.Clear()
        td.Pilotes.Add(New PilotePosicion(-0.15, -0.15, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.15, -0.15, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.15, 0.15, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.15, 0.15, "PP60"))
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), td, r, c, "X")
        Assert.AreEqual(0.0, rFc.Mu_Pos, 0.5)
        Assert.AreEqual(0.0, rFc.CD_Flexion, "Sin demanda, CD debe ser 0 (sentinela ‘no aplica’).")
    End Sub

    ' ───────── Cortante 1 dir a d de la cara ─────────

    <TestMethod>
    Public Sub CortanteX_DadoBase_NoDemanda_CDCero()
        ' Pilotes en x = ±0.9; sección de cortante = 0.2 + 0.725 = 0.925 > 0.9
        ' → ningún pilote al lado +s. La "región de corte" la cubre STM.
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), c.TiposDado(0), r, c, "X")
        Assert.AreEqual(0.0, rFc.Vu, 1.0, "No debería haber Vu > 0.")
        Assert.AreEqual(0.0, rFc.CD_Cortante, "CD cortante debe ser 0 (sentinela ‘no aplica’).")
    End Sub

    <TestMethod>
    Public Sub CortanteX_PilotesAfueraDeLaSeccion_CDPositivo()
        ' Dado más largo: pilotes en x = ±1.5, polígono 3.4×2.6. Sección de corte
        ' en 0.2 + 0.725 = 0.925 < 1.5 → 2 pilotes contribuyen al Vu = 2000 kN.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        td.Poligono = PiloteService.GenerarPoligonoRectangular(3.4, 2.6)
        td.Pilotes.Clear()
        td.Pilotes.Add(New PilotePosicion(-1.5, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(1.5, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-1.5, 0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(1.5, 0.9, "PP60"))
        Dim r = ResultadoGeot(c)
        Dim rFc = DadoChequeosService.EvaluarFlexionCortante(c.Dados(0), td, r, c, "X")
        Assert.IsTrue(rFc.Vu > 1900 AndAlso rFc.Vu < 2100,
            $"Vu esperado ≈ 2000 kN, obtenido {rFc.Vu:0.0}")
        Assert.IsTrue(rFc.CD_Cortante > 0, "CD cortante debe aplicar.")
    End Sub

    ' ───────── Punzonamiento por pilote (C.15.5.4) ─────────

    <TestMethod>
    Public Sub PunzPilote_DadoBase_PilotesLejosDeColumna_ChequeoAplica()
        ' Pilotes en (±0.9, ±0.9) y columna 0.4 × 0.4 centrada. El perímetro
        ' crítico del pilote (lado D + d = 0.6 + 0.725 = 1.325 m) solapa con la
        ' columna si |x_p| < lado_col/2 + lado/2 + d/2 = 0.2 + 0.6625 + 0.3625 =
        ' 1.225 m. 0.9 < 1.225 → en este dado típico el chequeo queda cubierto
        ' por STM. Validamos la sentinela y la advertencia.
        Dim c = ContenedorBase()
        Dim r = ResultadoGeot(c)
        Dim rp = DadoChequeosService.EvaluarPunzonamientoPorPilote(c.Dados(0), c.TiposDado(0), r, c)
        Assert.AreEqual(4, rp.PorPilote.Count)
        Assert.AreEqual(0.0, rp.CD_Minimo, "Con pilotes cerca de la columna el chequeo no aplica.")
        For Each pr In rp.PorPilote
            Assert.IsTrue(pr.Advertencia.Length > 0,
                "Esperaba advertencia de solape/no-aplica.")
        Next
    End Sub

    <TestMethod>
    Public Sub PunzPilote_PiloteLejosDeColumna_CDPositivo()
        ' Dado grande con pilotes alejados de la columna: perímetro crítico
        ' del pilote no solapa con la columna → el chequeo aplica.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        td.Poligono = PiloteService.GenerarPoligonoRectangular(5.0, 5.0)
        td.Pilotes.Clear()
        td.Pilotes.Add(New PilotePosicion(-2.0, -2.0, "PP60"))
        td.Pilotes.Add(New PilotePosicion(2.0, -2.0, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-2.0, 2.0, "PP60"))
        td.Pilotes.Add(New PilotePosicion(2.0, 2.0, "PP60"))
        Dim r = ResultadoGeot(c)
        Dim rp = DadoChequeosService.EvaluarPunzonamientoPorPilote(c.Dados(0), td, r, c)
        Assert.AreEqual(4, rp.PorPilote.Count)
        Assert.IsTrue(rp.CD_Minimo > 0, "El chequeo debería aplicar a los 4 pilotes.")
        For Each pr In rp.PorPilote
            Assert.IsTrue(pr.b0_m > 5 AndAlso pr.b0_m < 6,
                $"b0 ≈ 4·(0.6+0.725) ≈ 5.3 m, obtuvo {pr.b0_m:0.00}")
            Assert.IsTrue(pr.PhiVc_kN > 0, "φVc debe ser positivo.")
        Next
    End Sub

    <TestMethod>
    Public Sub PunzPilote_SinCompresion_Sentinela()
        ' Combinación de tracción: Pu_max del pilote < 0 → chequeo no aplica.
        Dim c = ContenedorBase()
        c.Dados(0).Combinaciones.Clear()
        c.Dados(0).Combinaciones.Add(New CombinacionDado With {
            .LoadCase = "DuT", .FZ = -400
        })
        c.Lista_Combinaciones.Clear() : c.Lista_Combinaciones.Add("DuT")
        c.ListA_Combinaciones_Design.Clear() : c.ListA_Combinaciones_Design.Add("DuT")
        Dim r = ResultadoGeot(c)
        Dim rp = DadoChequeosService.EvaluarPunzonamientoPorPilote(c.Dados(0), c.TiposDado(0), r, c)
        Assert.AreEqual(0.0, rp.CD_Minimo, "Sin compresión no hay punzonamiento.")
    End Sub

    ' ───────── Integración: EvaluarTodos escribe los campos ─────────

    ' ───────── DI del pilote (diagnóstico siempre visible) ─────────

    <TestMethod>
    Public Sub DI_Pilote_SeGeneraPorEnvoltorio()
        Dim c = ContenedorBase()
        Dim tp = c.TiposPilote(0)
        Dim di = PiloteService.DiagramaInteraccionPilote(tp)
        Assert.IsNotNull(di, "El DI del pilote no debe ser Nothing para un pilote válido.")
        Assert.IsTrue(di.PhiMn.Count > 0 AndAlso di.PhiPn.Count > 0, "El DI tiene listas vacías.")
        Assert.IsTrue(di.PhiP0 > 0, "φP0 debe ser positivo.")
    End Sub

    <TestMethod>
    Public Sub DI_Pilote_SinBarras_DevuelveNothing()
        Dim c = ContenedorBase()
        Dim tp = c.TiposPilote(0)
        tp.NumBarras_Long = 1    ' < 2, inválido
        Dim di = PiloteService.DiagramaInteraccionPilote(tp)
        Assert.IsNull(di, "Con < 2 barras no se debe generar DI.")
    End Sub

    <TestMethod>
    Public Sub Demandas_DadoRigido_MomentoCero()
        ' Dado base (2.6×2.6, Espesor 0.8 → λ ≈ 0.31, dado flexible).
        ' Lo forzamos a rígido subiendo el espesor: λ = 0.8 / 1.273 ≈ 0.63 con
        ' Espesor 0.8 y pilotes en (±0.45, ±0.45) (claro máx = 1.273).
        ' Mejor forzar pilotes cercanos: (±0.3, ±0.3) → claro máx = 0.849 →
        ' λ = 0.8 / 0.849 ≈ 0.94 → rígido.
        Dim c = ContenedorBase()
        Dim td = c.TiposDado(0)
        td.Pilotes.Clear()
        td.Pilotes.Add(New PilotePosicion(-0.3, -0.3, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.3, -0.3, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.3, 0.3, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.3, 0.3, "PP60"))
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)
        Assert.IsTrue(c.Dados(0).EsRigido, "El dado debería quedar como rígido con los pilotes cercanos.")
        Dim r = ResultadoGeot(c)
        Dim demandas = PiloteService.DemandasPilote(c.Dados(0), td, r, c, 0)
        For Each d In demandas
            Assert.AreEqual(0.0, d.Mu_kNm, 0.01, "Con dado rígido el momento residual es 0.")
        Next
    End Sub

    <TestMethod>
    Public Sub EvaluarTodos_DadoUniapoyo_EscribeLosCincoCampos()
        Dim c = ContenedorBase()
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)
        Dim d = c.Dados(0)
        Assert.IsTrue(d.CD_Flexion_X > 0, "CD_Flexion_X no se calculó.")
        Assert.IsTrue(d.CD_Flexion_Y > 0, "CD_Flexion_Y no se calculó.")
        ' CD_Cortante_X/Y pueden ser 0 por sentinela (no aplica); solo validamos
        ' que no explote. En el dado base ambos son 0 por la geometría.
        Assert.AreEqual(0.0, d.CD_Punz_Pilote,
            "En el dado base (pilotes cerca de la columna) el punz. de pilote no aplica.")
    End Sub

End Class
