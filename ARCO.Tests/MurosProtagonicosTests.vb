Imports System.Collections.Generic
Imports System.Data
Imports System.Globalization
Imports System.IO
Imports System.Runtime.Serialization.Formatters.Binary
Imports DocumentFormat.OpenXml.Wordprocessing
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Muros protagónicos (criterio por proyecto + ajustes a mano), límites de ALR del proyecto y
''' torsión preliminar. Decisiones del ingeniero del 2026-12-10.
''' </summary>
<TestClass>
Public Class MurosProtagonicosTests

    Private Shared Function N(corte As MurosMacroService.eCorteProtagonicos, ParamArray porc As Double()) As Integer
        Dim motivo As MurosMacroService.eCorteProtagonicos
        Dim k = MurosMacroService.NumeroProtagonicos(porc, New MurosMacroService.CriterioProtagonicos(), motivo)
        Assert.AreEqual(corte, motivo)
        Return k
    End Function

    Private Shared Function Muros(dirr As eDireccion, prefijo As String, ParamArray porc As Single()) As List(Of Muro)
        Return porc.Select(Function(p, i) New Muro With {.Name = prefijo & (i + 1), .Label = prefijo & (i + 1), .Direccion = dirr, .Porc_Vs = p}).ToList()
    End Function

    Private Shared Function Proyecto3() As cMuros
        Dim cm As New cMuros()
        cm.Lista_Muros = Muros(eDireccion.X, "MX", 0.3F, 0.28F, 0.12F, 0.1F, 0.1F, 0.1F)
        cm.Lista_Muros.AddRange(Muros(eDireccion.Y, "MY", 0.5F, 0.3F, 0.2F))
        Return cm
    End Function

    <TestMethod>
    Public Sub Regla_ElSaltoAntesDelMinimoNoCorta()
        ' 25 % y luego 10 %: salto, pero solo van 25 % → sigue hasta pasar el 40 %.
        Assert.AreEqual(3, N(MurosMacroService.eCorteProtagonicos.Salto, 0.25, 0.1, 0.09, 0.05, 0.05))
    End Sub

    <TestMethod>
    Public Sub Regla_SinSaltoParaEnElTope()
        ' La Colina en Y: muros parecidos, sin salto. Antes entraban casi todos (99 %).
        Assert.AreEqual(8, N(MurosMacroService.eCorteProtagonicos.Tope, Enumerable.Repeat(0.1, 10).ToArray()))
    End Sub

    <TestMethod>
    Public Sub Regla_BordesExactos()
        Assert.AreEqual(2, N(MurosMacroService.eCorteProtagonicos.Salto, 0.2, 0.2, 0.15, 0.1), "40 % exacto ya cumple y 0.15/0.20 = 75 % es salto")
        Assert.AreEqual(0, N(MurosMacroService.eCorteProtagonicos.SinDato, 0, 0))
        Assert.AreEqual(2, N(MurosMacroService.eCorteProtagonicos.Todos, 0.2, 0.15, 0), "un muro sin cortante no entra")
    End Sub

    <TestMethod>
    Public Sub Seleccion_AlternarEsAjuste_YVolverLoBorra()
        Dim cm = Proyecto3()
        Dim s As New SeleccionProtagonicos(cm)
        Assert.AreEqual(2, s.Resumen(eDireccion.X).Item1)
        s.Alternar(s.Filas(eDireccion.X)(4))        ' MX5 entra
        s.Alternar(s.Filas(eDireccion.X)(0))        ' MX1 sale
        Assert.AreEqual(1, s.Filas(eDireccion.X)(4).Ajuste)
        Assert.AreEqual(-1, s.Filas(eDireccion.X)(0).Ajuste)
        Assert.AreEqual(2, s.NumeroAjustes)
        Assert.AreEqual(0.38, s.Resumen(eDireccion.X).Item2, 0.0001)
        s.Alternar(s.Filas(eDireccion.X)(0))
        Assert.AreEqual(1, s.NumeroAjustes, "volver a lo que dice la regla no deja ajuste")
        Assert.IsTrue(cm.Lista_Muros.TrueForAll(Function(m) m.TipoMuro = cm.Lista_Muros(0).TipoMuro), "el borrador no toca el proyecto")
    End Sub

    <TestMethod>
    Public Sub Seleccion_MoverElMinimoCambiaElGrupo()
        Dim s As New SeleccionProtagonicos(Proyecto3())
        s.Criterio.Minimo = 0.65
        s.Recalcular()
        ' 0.30 + 0.28 + 0.12 = 70 %; de ahí no hay salto (0.10/0.12 = 83 %) y el tope llega con 0.10 más.
        Assert.AreEqual(4, s.Resumen(eDireccion.X).Item1)
        Assert.AreEqual(2, s.ResumenEmpresa(eDireccion.X).Item1, "la referencia no se mueve")
    End Sub

    <TestMethod>
    Public Sub Ajustes_YCriterio_SobrevivenAlGuardarYAbrir()
        Dim cm = Proyecto3()
        Dim s As New SeleccionProtagonicos(cm)
        s.Criterio.Maximo = 0.6
        s.Recalcular()
        s.Alternar(s.Filas(eDireccion.Y)(2))
        s.Guardar(cm)
        MurosMacroService.ActualizarProtagonicos(cm)      ' lo que hace Calcular
        Dim bf As New BinaryFormatter()
        Dim copia As cMuros
        Using ms As New MemoryStream()
            bf.Serialize(ms, cm)
            ms.Position = 0
            copia = DirectCast(bf.Deserialize(ms), cMuros)
        End Using
        Assert.AreEqual(0.6F, copia.Opt_Prot_Maximo)
        Dim my3 = copia.Lista_Muros.Find(Function(m) m.Name = "MY3")
        Assert.AreEqual(eTipoMuro.Protagonico, my3.TipoMuro)
        my3.TipoMuro = eTipoMuro.Complemento
        MurosMacroService.ActualizarProtagonicos(copia)
        Assert.AreEqual(eTipoMuro.Protagonico, my3.TipoMuro, "el ajuste a mano manda sobre la regla")
    End Sub

    <TestMethod>
    Public Sub EsmViejo_TomaLosValoresDeLaEmpresa()
        Dim cm As New cMuros With {.Opt_ALR_Limite = 0, .Opt_ALR_Alerta = 0, .Opt_ALR_Moderado = 0, .Opt_Prot_Minimo = 0,
                                   .Opt_Prot_Maximo = 0, .Opt_Prot_Salto = 0, .Prot_Incluidos = Nothing, .Prot_Excluidos = Nothing}
        Dim lim = MurosFichaService.LimitesALR.De(cm)
        Assert.AreEqual(0.35, lim.Limite) : Assert.AreEqual(0.25, lim.Alerta) : Assert.AreEqual(0.2, lim.Moderado)
        Dim cr = MurosMacroService.CriterioProtagonicos.De(cm)
        Assert.AreEqual(0.4, cr.Minimo) : Assert.AreEqual(0.8, cr.Maximo) : Assert.AreEqual(0.75, cr.Salto)
        Assert.AreEqual(0, cm.Prot_Incluidos.Count + cm.Prot_Excluidos.Count)
    End Sub

    <TestMethod>
    Public Sub Reporte_DiceElCriterioYLosAjustes()
        Dim p As New Proyecto()
        p.Elementos.Muros = Proyecto3()
        Dim s As New SeleccionProtagonicos(p.Elementos.Muros)
        s.Alternar(s.Filas(eDireccion.X)(5))
        s.Alternar(s.Filas(eDireccion.X)(1))
        s.Guardar(p.Elementos.Muros)
        Dim d = InformeEstadoMurosDatos.Recopilar(p)
        Dim t = InformeEstadoMurosRedaccion.Protagonicos(d)
        For Each esperado In {"al menos el 40 %", "alcanzar el 80 %", "se incluyó MX6", "se retiró MX2", "2 muros protagónicos", "con el 40 % del cortante"}
            StringAssert.Contains(t, esperado)
        Next
        Assert.IsNotNull(InformeEstadoMurosGraficos.Protagonicos(d))
    End Sub

    ' ── ALR ──────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub ALR_AvisaEnProtagonicosDesdeElNivelDeAviso_YUsaElLimiteDelProyecto()
        Dim d As New DatosInformeEstado()
        d.ALR.Add(New MuroALRInforme With {.Label = "MX1", .Direccion = eDireccion.X, .Protagonico = True, .ALR_G = 0.12, .ALR_D = 0.28})
        Dim s = InformeEstadoMurosRedaccion.ALR(d)
        Assert.AreEqual(VerificacionInforme.Cumple, s.Verificacion, "el aviso no cambia el veredicto")
        StringAssert.Contains(s.Texto, "MX1 (28 %) pasan del nivel de aviso de 25 %")
        d.LimALR.Limite = 0.275
        s = InformeEstadoMurosRedaccion.ALR(d)
        Assert.AreEqual(VerificacionInforme.NoCumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "27,5 %")
        Assert.IsNotNull(InformeEstadoMurosGraficos.ALRMuros(d))
    End Sub

    ' ── Torsión ──────────────────────────────────────────────────────────────

    ''' <summary>3 pisos; U promedio = 10, 20, 30 mm; U máximo con Δmáx/Δprom = 1.1, 1.3 y 1.5 de abajo hacia arriba.</summary>
    Private Shared Function TablaMaxAvg() As DataTable
        Dim dt As New DataTable()
        For Each c In {"Story", "Output Case", "Case Type", "Step Type", "Direction", "Maximum", "Average", "Ratio"}
            dt.Columns.Add(c)
        Next
        Dim fila = Sub(piso As String, caso As String, tipo As String, dirr As String, mx As Double, av As Double)
                       dt.Rows.Add(piso, caso, tipo, "", dirr, mx.ToString(CultureInfo.InvariantCulture), av.ToString(CultureInfo.InvariantCulture), "")
                   End Sub
        Dim maxi = {0.039, 0.024, 0.011}, prom = {0.03, 0.02, 0.01}
        For i = 0 To 2
            Dim piso = "P" & (3 - i)
            fila(piso, "SismoX", "LinStatic", "X", maxi(i), prom(i))
            fila(piso, "SismoX", "LinStatic", "Y", 0.001 * (3 - i), 0.00001 * (3 - i))     ' transversal: relación de 100 sin sentido
            fila(piso, "SismoY", "LinStatic", "Y", prom(i), prom(i))
            fila(piso, "CM", "LinStatic", "X", 0.0005 * (3 - i), 0.0001 * (3 - i))          ' gravedad
            fila(piso, "Modal", "LinModEigen", "X", 9, 1)
        Next
        Return dt
    End Function

    <TestMethod>
    Public Sub Torsion_RelacionDeDerivasPorPiso_SoloSismoEnLaDireccion()
        Dim x = MurosTorsionService.PorPiso(TablaMaxAvg(), "X")
        CollectionAssert.AreEqual({"P1", "P2", "P3"}, x.Select(Function(t) t.Piso).ToArray())
        Assert.AreEqual(1.1, x(0).Relacion, 0.000001)
        Assert.AreEqual(1.3, x(1).Relacion, 0.000001)
        Assert.AreEqual(1.5, x(2).Relacion, 0.000001, "derivas, no desplazamientos (que darían 1.30)")
        Assert.AreEqual("SismoX", x(2).Caso)
        Dim y = MurosTorsionService.PorPiso(TablaMaxAvg(), "Y")
        Assert.IsTrue(y.TrueForAll(Function(t) Math.Abs(t.Relacion - 1) < 0.000001))
    End Sub

    <TestMethod>
    Public Sub Torsion_CasosConNombreDesconocido_TomaElQueDominaYNoLaGravedad()
        Dim dt = TablaMaxAvg()
        For Each r As DataRow In dt.Rows
            r("Output Case") = r("Output Case").ToString().Replace("SismoX", "Caso A").Replace("SismoY", "Caso B")
        Next
        Dim x = MurosTorsionService.PorPiso(dt, "X")
        Assert.AreEqual(3, x.Count)
        Assert.IsTrue(x.TrueForAll(Function(t) t.Caso = "Caso A"))
    End Sub

    <TestMethod>
    Public Sub Torsion_SinPromedioOSinTabla_QuedaSinDato()
        Assert.AreEqual(0, MurosTorsionService.PorPiso(Nothing, "X").Count)
        Dim dt = TablaMaxAvg()
        dt.Columns.Remove("Average")
        Assert.AreEqual(0, MurosTorsionService.PorPiso(dt, "X").Count)
        StringAssert.Contains(InformeEstadoMurosRedaccion.Torsion(New DatosInformeEstado()), "no se evaluó")
    End Sub

    <TestMethod>
    Public Sub FactorForma_Advierte35_YLeeTorsionPorTipo()
        Dim d As New DatosInformeEstado With {.FactorForma = 3.63}
        d.TorsionX = MurosTorsionService.PorPiso(TablaMaxAvg(), "X")
        d.TorsionY = MurosTorsionService.PorPiso(TablaMaxAvg(), "Y")
        Dim s = InformeEstadoMurosRedaccion.FactorForma(d)
        Assert.AreEqual(VerificacionInforme.Informativo, s.Verificacion)
        StringAssert.Contains(s.Texto, "ADVERTENCIA: la relación BL/BT = 3,63")
        StringAssert.Contains(s.Texto, "1,50 en X (piso P3, SismoX)")
        StringAssert.Contains(s.Texto, "tipo 1bP")
        Assert.AreEqual(2, InformeEstadoMurosRedaccion.Recomendaciones(d).FindAll(Function(x) x.Contains("BL/BT") OrElse x.Contains("φp")).Count)
        d.FactorForma = 3.49
        Assert.IsFalse(InformeEstadoMurosRedaccion.FactorForma(d).Texto.Contains("ADVERTENCIA"))
        Assert.IsNotNull(InformeEstadoMurosGraficos.FactorForma(d), "con torsión hay figura aunque no haya huella")
    End Sub

    <TestMethod>
    Public Sub Docx_ResaltaSoloLaLineaDeAdvertencia()
        Dim p As New Paragraph(New Run(New RunProperties(New Italic()), New Text("{Obs}")))
        InformeEstadoMurosService.ReemplazarEnParrafo(p, New Dictionary(Of String, String) From {
            {"Obs", "primera" & vbCrLf & "ADVERTENCIA: ojo" & vbCrLf & "tercera"}})
        InformeEstadoMurosService.ResaltarAdvertencias(p)
        Dim runs = p.Elements(Of Run)().ToList()
        Assert.AreEqual(3, runs.Count)
        Assert.AreEqual("ADVERTENCIA: ojo", runs(1).InnerText)
        Assert.IsNotNull(runs(1).RunProperties.Bold)
        Assert.AreEqual("C00000", runs(1).RunProperties.Color.Val.Value)
        Assert.IsNotNull(runs(1).RunProperties.Italic, "conserva el formato de la plantilla")
        Assert.IsNull(runs(0).RunProperties.Bold)
        Assert.IsNull(runs(2).RunProperties.Bold)
        Assert.AreEqual("primeraADVERTENCIA: ojotercera", p.InnerText)
        Assert.AreEqual(2, p.Descendants(Of Break)().Count())
    End Sub

End Class
