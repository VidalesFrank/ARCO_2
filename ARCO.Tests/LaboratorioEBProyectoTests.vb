Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.LaboratorioEB

''' <summary>
''' MuroLabFactory: un muro del proyecto entra al laboratorio sin modificarse y, si es el
''' muro de referencia "disfrazado" de muro de ARCO, da lo mismo que el de referencia.
''' </summary>
<TestClass>
Public Class LaboratorioEBProyectoTests

    Private Const Z_BASE As Single = 2.0F      ' cota de la base ≠ 0 a propósito

    Private Shared Function MuroDeArco(Optional mu As Single = 5000, Optional vu As Single = 400,
                                       Optional dir As eNumeradores.eDireccion = eNumeradores.eDireccion.X) As Muro
        Dim barras = ReferenciaLabEB.Seccion().Barras
        Dim m As New Muro With {.Label = "MW-REF", .Name = "MW-REF", .Direccion = dir, .Hw = 30.0F, .Lw = 4.0F, .tw = 0.25F}
        For i = 0 To 9
            Dim z = 3.0F * i
            Dim s As New SeccionMuro With {
                .Piso = $"P{i + 1}", .Coor_Z_Bot = Z_BASE + z, .Coor_Z_Top = Z_BASE + z + 3.0F,
                .Lw_Planos = 4.0F, .tw_Planos = 0.25F, .fc = 28, .fy = 420, .Direccion_Muro = dir}
            s.ListaRefuerzoCompleto_Bot.AddRange(barras.Select(Function(b) New RefuerzoSimple(b.Id_Patron, b.Name_Barra, b.Db, b.Asb, b.Coordenada_X, b.Coordenada_Y)))
            s.Lista_Combinaciones.Add(New SeccionMuro.Fuerzas_Elementos With {
                .Name = "SX", .TieneFuerzasConSigno = True, .P_ConSigno = True,
                .P_Bot = CSng(3000 * (1 - z / 30.0)), .M3_Bot = mu, .V2_Bot = vu,
                .P_Top = CSng(3000 * (1 - (z + 3) / 30.0)), .M3_Top = mu, .V2_Top = vu})
            m.Lista_Secciones.Add(s)
        Next
        ' desordenadas a propósito: la fábrica ordena por cota
        m.Lista_Secciones.Reverse()
        Return m
    End Function

    Private Shared Function Muros(Optional du As Single = 0.285F) As cMuros
        Dim c As New cMuros With {.D_Techo_X = du, .D_Techo_Y = du, .Combinaciones_C_Validadas = True, .Opt_Factor_CLim = 0.9F}
        c.ListA_Combinaciones_Design = New List(Of String) From {"SX"}
        c.Lista_Combinaciones_C_X = New List(Of String) From {"SX"}
        c.Lista_Combinaciones_C_Y = New List(Of String)
        Return c
    End Function

    <TestMethod>
    Public Sub Fabrica_NivelesDesdeLaBase_PuYCDeArco()
        Dim r = MuroLabFactory.Crear(MuroDeArco(), Muros(), eNumeradores.eDisipasion.DES)
        Assert.IsTrue(r.Evaluable, String.Join(" | ", r.Avisos))
        Assert.AreEqual(11, r.Muro.Niveles.Count)
        Assert.AreEqual(0.0, r.Muro.Niveles(0).Z, 0.000001, "z se mide desde la base del muro, no desde la cota")
        Assert.AreEqual(30.0, r.Muro.H, 0.000001)
        Assert.AreEqual("P1", r.Muro.Niveles(0).Nombre)
        Assert.AreEqual(3000.0, r.Pu(0), 0.5)
        Assert.AreEqual(0.80736, r.CArco(0), 0.001, "c de ARCO = cálculo a mano del documento")
        Assert.AreEqual(4.0 / (600 * 0.0095), r.ClimArco(0), 0.0001)
        Assert.IsNull(r.Secciones.Last(), "la cubierta no tiene sección")
        Assert.IsTrue(Double.IsNaN(r.Muro.Niveles(5).U), "ARCO no tiene desplazamientos de piso: no se inventan")
        Assert.AreEqual(0.285, r.Muro.Niveles.Last().U, 0.000001)
    End Sub

    <TestMethod>
    Public Sub Fabrica_MuroDeReferenciaDisfrazado_DaLoMismoQueLaReferencia()
        Dim r = MuroLabFactory.Crear(MuroDeArco(), Muros(), eNumeradores.eDisipasion.DES)
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = r.DeltaU, .DerivaMinima = r.DerivaMinima}
        Dim todos = MuroLabFactory.Evaluador(r).EvaluarTodos(p)
        Dim a = todos("A")
        Assert.AreEqual(1.1505, a.Metodo.Niveles(0).Indice, 0.001)
        Assert.AreEqual(0.4074, a.LEBh(0), 0.001)
        For i = 0 To 9
            Assert.AreEqual(r.CArco(i), a.Muro.Niveles(i).Cnom, 0.0005, $"Cnom del laboratorio = c de ARCO en {r.Muro.Niveles(i).Nombre}")
        Next
        Assert.AreEqual(1.709, todos("F").Metodo.Niveles(0).Indice, 0.005, "F solo necesita δu")
        Assert.IsTrue(todos("D").Metodo.Niveles.All(Function(x) x.Estado = EstadoEval.NoEvaluable), "sin desplazamientos de piso D no se evalúa")
        Assert.IsTrue(todos("E").Metodo.Niveles.All(Function(x) x.Estado = EstadoEval.NoEvaluable))
    End Sub

    <TestMethod>
    Public Sub Fabrica_ExtensionVertical_UsaMuSobre4Vu()
        Dim r = MuroLabFactory.Crear(MuroDeArco(mu:=8000, vu:=400), Muros(), eNumeradores.eDisipasion.DES)
        Dim a = MuroLabFactory.Evaluador(r).Evaluar(New MetodoA_NSR10(), New ParametrosLabEB With {.DeltaObjetivo = r.DeltaU})
        Assert.IsTrue(a.RequiereNormativo)
        Assert.AreEqual(5.0, a.ExtensionVerticalNormativa, 0.0001, "max(lw, Mu/4Vu) = max(4, 8000/1600)")
        Assert.AreEqual("", a.AvisoExtension)
    End Sub

    <TestMethod>
    Public Sub Fabrica_SinCombinacionesEnLaDireccion_NoEvaluableYAvisa()
        Dim r = MuroLabFactory.Crear(MuroDeArco(dir:=eNumeradores.eDireccion.Y), Muros(), eNumeradores.eDisipasion.DES)
        Assert.IsFalse(r.Evaluable)
        Assert.IsTrue(Double.IsNaN(r.Pu(0)))
        Assert.IsTrue(r.Avisos.Any(Function(x) x.Contains("Sin Pu gobernante")))
        Dim a = MuroLabFactory.Evaluador(r).Evaluar(New MetodoA_NSR10(), New ParametrosLabEB With {.DeltaObjetivo = r.DeltaU})
        Assert.AreEqual(EstadoEval.NoEvaluable, a.Metodo.Niveles(0).Estado, "sin Pu no hay C y sin C no hay índice")
    End Sub

    <TestMethod>
    Public Sub Fabrica_DMO_YSinDeltaU()
        Dim r = MuroLabFactory.Crear(MuroDeArco(), Muros(du:=0), eNumeradores.eDisipasion.DMO)
        Assert.AreEqual(0.0035, r.DerivaMinima, 0.0000001)
        Assert.IsTrue(Double.IsNaN(r.DeltaU))
        Assert.IsTrue(r.Avisos.Any(Function(x) x.Contains("Sin δu")))
    End Sub

    <TestMethod>
    Public Sub Fabrica_NoModificaElMuro()
        Dim m = MuroDeArco()
        Dim antes = m.Lista_Secciones.Select(Function(s) (s.Piso, s.C_I_Bot_ARCO, s.Pu_Gob_Bot, s.ListaRefuerzoCompleto_Bot.Count)).ToList()
        Dim r = MuroLabFactory.Crear(m, Muros(), eNumeradores.eDisipasion.DES)
        MuroLabFactory.Evaluador(r).EvaluarTodos(New ParametrosLabEB With {.DeltaObjetivo = 0.285})
        Dim despues = m.Lista_Secciones.Select(Function(s) (s.Piso, s.C_I_Bot_ARCO, s.Pu_Gob_Bot, s.ListaRefuerzoCompleto_Bot.Count)).ToList()
        CollectionAssert.AreEqual(antes, despues, "el laboratorio es de solo lectura")
        Assert.AreEqual("P10", m.Lista_Secciones(0).Piso, "ni siquiera reordena la lista original")
    End Sub

    <TestMethod>
    Public Sub Candidatos_SoloMurosConRefuerzo()
        Dim c = Muros()
        Dim conRef = MuroDeArco()
        Dim sinRef As New Muro With {.Label = "MW-0"}
        sinRef.Lista_Secciones.Add(New SeccionMuro With {.Piso = "P1", .Lw_Planos = 3, .tw_Planos = 0.2F})
        c.Lista_Muros = New List(Of Muro) From {sinRef, conRef}
        Dim l = MuroLabFactory.Candidatos(c)
        Assert.AreEqual(1, l.Count)
        Assert.AreEqual("MW-REF", l(0).Label)
    End Sub

End Class
