Imports System.IO
Imports System.Runtime.Serialization.Formatters.Binary
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>Elementos de borde leídos para la planta: estado por extremo y lado I/D según el AxisAngle.</summary>
<TestClass>
Public Class MurosEBPlantaServiceTests

    Private Shared Function SecConEB(Optional lReq As Single = 0.45F, Optional lCol As Single = 0.5F,
                                     Optional ashCol As Single = 1.2F, Optional ashReq As Single = 1.0F) As SeccionMuro
        Dim s As New SeccionMuro With {.Piso = "P1", .Lw_Planos = 4}
        s.Req_EB_I_Bot_Esp = True
        s.EB_I_Bot.L_EB_Req = lReq : s.EB_I_Bot.L_EB = lCol
        s.EB_I_Bot.RefH_Req = ashReq : s.EB_I_Bot.RefH.Acero_T = ashCol
        Return s
    End Function

    <TestMethod>
    Public Sub Extremo_SinRequerimientoNoRequiere()
        Dim e = MurosEBPlantaService.Extremo(SecConEB(), esI:=False)
        Assert.IsFalse(e.Requiere)
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.NoRequiere, e.Estado)
    End Sub

    <TestMethod>
    Public Sub Extremo_EstadosEnOrden()
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.Cumple, MurosEBPlantaService.Extremo(SecConEB(), True).Estado)
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.Corto, MurosEBPlantaService.Extremo(SecConEB(lCol:=0.4F), True).Estado)
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.SinRefuerzo, MurosEBPlantaService.Extremo(SecConEB(lCol:=0), True).Estado)
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.AshInsuficiente, MurosEBPlantaService.Extremo(SecConEB(ashCol:=0.85F), True).Estado)
        Assert.AreEqual(MurosEBPlantaService.eEstadoEB.Cumple, MurosEBPlantaService.Extremo(SecConEB(ashCol:=0.896F), True).Estado,
                        "0.896 se muestra 0.90: cumple")
    End Sub

    <TestMethod>
    Public Sub Extremo_CombinaTopYBotYSoloCuentaLosQueRequieren()
        Dim s = SecConEB(lReq:=0.3F, lCol:=0.6F, ashCol:=1.5F)
        s.Req_EB_I_Top_NoEsp = True
        s.EB_I_Top.L_EB_Req = 0.55F : s.EB_I_Top.L_EB = 0.6F : s.EB_I_Top.RefH_Req = 1 : s.EB_I_Top.RefH.Acero_T = 1.1F
        s.EB_D_Top.RefH_Req = 1 : s.EB_D_Top.RefH.Acero_T = 0.1F       ' D no requiere: no contamina a I
        Dim e = MurosEBPlantaService.Extremo(s, True)
        Assert.IsTrue(e.Especial, "basta con que uno sea especial")
        Assert.AreEqual(0.55, e.LReq, 0.0001)
        Assert.AreEqual(1.1, e.AshRel, 0.0001)
    End Sub

    <TestMethod>
    Public Sub Indice_EsElMinimoDeAshYLargo()
        Assert.AreEqual(1.1, MurosEBPlantaService.IndiceSeccion(SecConEB(lReq:=0.4F, lCol:=0.5F, ashCol:=1.1F)), 0.0001, "gobierna Ash")
        Assert.AreEqual(0.625, MurosEBPlantaService.IndiceSeccion(SecConEB(lReq:=0.8F, lCol:=0.5F, ashCol:=1.2F)), 0.0001, "gobierna el largo")
        Assert.AreEqual(0.0, MurosEBPlantaService.IndiceSeccion(SecConEB(lReq:=0.7F, lCol:=0, ashCol:=0, ashReq:=0)), 0.0001,
                        "requerido sin colocar = no cumple, no sin dato")
        Assert.IsTrue(Double.IsNaN(MurosEBPlantaService.IndiceSeccion(SecConEB(lReq:=0, lCol:=0, ashCol:=0, ashReq:=0))), "sin ningún dato")
        Assert.IsTrue(Double.IsNaN(MurosEBPlantaService.IndiceSeccion(New SeccionMuro())), "no requiere")
    End Sub

    <TestMethod>
    Public Sub IEnCoordenadaMenor_SegunAxisAngle()
        Dim mx As New Muro With {.Direccion = eNumeradores.eDireccion.X}
        Assert.IsTrue(MurosEBPlantaService.IEnCoordenadaMenor(mx), "sin ángulo: I a la izquierda")
        mx.AxisAngle = 0 : Assert.IsTrue(MurosEBPlantaService.IEnCoordenadaMenor(mx))
        mx.AxisAngle = 180 : Assert.IsFalse(MurosEBPlantaService.IEnCoordenadaMenor(mx), "a 180° I queda a la derecha")
        Dim my As New Muro With {.Direccion = eNumeradores.eDireccion.Y, .AxisAngle = 90}
        Assert.IsTrue(MurosEBPlantaService.IEnCoordenadaMenor(my))
        my.AxisAngle = 270 : Assert.IsFalse(MurosEBPlantaService.IEnCoordenadaMenor(my))
        my.AxisAngle = -90 : Assert.IsFalse(MurosEBPlantaService.IEnCoordenadaMenor(my))
    End Sub

    <TestMethod>
    Public Sub Muro_AxisAngleSobreviveAlGuardarYNuevoEsDesconocido()
        Assert.IsTrue(Double.IsNaN(New Muro().AxisAngle))
        Dim m As New Muro With {.Label = "M1", .AxisAngle = 180}
        Dim bf As New BinaryFormatter()
        Using ms As New MemoryStream()
            bf.Serialize(ms, m)
            ms.Position = 0
            Assert.AreEqual(180.0, CType(bf.Deserialize(ms), Muro).AxisAngle)
        End Using
    End Sub

End Class
