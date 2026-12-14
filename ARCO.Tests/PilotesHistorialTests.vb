Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Linq
Imports ARCO

''' <summary>Deshacer (Ctrl+Z) de giros, posición y grupos en Pilotes.</summary>
<TestClass>
Public Class PilotesHistorialTests

    Private Shared Function Contenedor() As cPilotes
        Dim c As New cPilotes()
        For i = 1 To 3
            Dim d As New Dado With {.JointLabel = "J" & i, .NombreTipoDado = "D1", .X_Global = i * 1.5, .AnguloPlanta = 0}
            d.Combinaciones.Add(New CombinacionDado With {.LoadCase = "U1", .FZ = 1000 * i})
            c.Dados.Add(d)
        Next
        Return c
    End Function

    <TestMethod>
    Public Sub Deshacer_Giro_YPosicion()
        Dim c = Contenedor()
        Dim h As New PilotesHistorial()
        Dim d = c.Dados(0)
        h.Registrar(c, "giro")
        d.AnguloPlanta = 30
        h.Registrar(c, "posición")
        d.ModoInsercion = eInsercionDado.Manual : d.CentroManual_X = 4 : d.CentroManual_Y = 2

        Assert.AreEqual("posición", h.ProximaDescripcion)
        Assert.AreEqual("posición", h.Deshacer(c))
        Assert.AreEqual(eInsercionDado.SegunTipo, d.ModoInsercion)
        Assert.AreEqual(0, d.CentroManual_X, 1.0E-12)
        Assert.AreEqual(30, d.AnguloPlanta, 1.0E-12, "Solo se deshace el último paso.")
        Assert.AreEqual("giro", h.Deshacer(c))
        Assert.AreEqual(0, d.AnguloPlanta, 1.0E-12)
        Assert.IsFalse(h.PuedeDeshacer)
        Assert.IsNull(h.Deshacer(c), "Pila vacía: no hace nada.")
    End Sub

    <TestMethod>
    Public Sub DeshacerAgrupar_DevuelveLosApoyosOriginales()
        ' No es lo mismo que Desagrupar: vuelven las MISMAS instancias, con su
        ' giro, tipo y blindaje manual, en el mismo orden.
        Dim c = Contenedor()
        Dim j2 = c.Dados(1)
        j2.AnguloPlanta = 45 : j2.AsignacionManual = True
        Dim ordenAntes = c.Dados.ToList()
        Dim h As New PilotesHistorial()
        h.Registrar(c, "agrupar")
        DadoCombinadoService.Agrupar(c, c.Dados(0), {c.Dados(1), c.Dados(2)})
        Assert.AreEqual(1, c.Dados.Count)
        Assert.AreEqual(eInsercionDado.CentradoEnApoyos, c.Dados(0).ModoInsercion)

        h.Deshacer(c)
        CollectionAssert.AreEqual(ordenAntes, c.Dados)
        Assert.IsFalse(c.Dados(0).EsCombinado())
        Assert.AreEqual(eInsercionDado.SegunTipo, c.Dados(0).ModoInsercion)
        Assert.AreSame(j2, c.Dados(1))
        Assert.AreEqual(45, j2.AnguloPlanta, 1.0E-12)
        Assert.IsTrue(j2.AsignacionManual)
    End Sub

    <TestMethod>
    Public Sub DeshacerDesagrupar_VuelveAlDadoCombinado()
        Dim c = Contenedor()
        DadoCombinadoService.Agrupar(c, c.Dados(0), {c.Dados(1)})
        Dim principal = c.Dados(0)
        principal.CD_Flexion_Combinado = 1.2
        Dim h As New PilotesHistorial()
        h.Registrar(c, "desagrupar")
        DadoCombinadoService.Desagrupar(c, principal)
        Assert.AreEqual(3, c.Dados.Count)

        h.Deshacer(c)
        Assert.AreEqual(2, c.Dados.Count)
        Assert.AreSame(principal, c.Dados(0))
        Assert.IsTrue(principal.EsCombinado())
        Assert.AreEqual("J2", principal.ApoyosAgrupados(0).JointLabel)
        Assert.AreEqual(eInsercionDado.CentradoEnApoyos, principal.ModoInsercion)
    End Sub

    <TestMethod>
    Public Sub Limite_DescartaLasMasViejas()
        Dim c = Contenedor()
        Dim h As New PilotesHistorial()
        For i = 1 To PilotesHistorial.LIMITE + 5
            h.Registrar(c, "paso " & i)
        Next
        Assert.AreEqual(PilotesHistorial.LIMITE, h.Cantidad)
        Assert.AreEqual("paso " & (PilotesHistorial.LIMITE + 5), h.ProximaDescripcion)
        h.DescartarUltima()
        Assert.AreEqual("paso " & (PilotesHistorial.LIMITE + 4), h.ProximaDescripcion)
        h.Limpiar()
        Assert.IsFalse(h.PuedeDeshacer)
    End Sub

End Class
