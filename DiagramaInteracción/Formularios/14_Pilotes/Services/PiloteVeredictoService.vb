Imports System.Linq

''' <summary>
''' Veredicto de un apoyo con pilotes: ÚNICA definición (2026-12-14).
'''
''' Hasta esa fecha la regla estaba copiada en el VM (dos veces) y en el Excel,
''' y solo miraba los 4 C/D de los pilotes (geotécnico y estructural, en
''' compresión y tracción): un dado que fallaba a punzonamiento o STM salía
''' "cumple" en los indicadores, el % de cumplimiento y el Top-10.
'''
''' Ahora entra todo C/D calculado del apoyo, de los pilotes y del dado.
''' Convención del módulo: C/D = 0 es "no aplica" y no participa.
''' Umbral: PiloteService.UMBRAL_CD (= Funciones_00_Varias.UMBRAL_CD).
''' </summary>
Public Module PiloteVeredictoService

    Public Enum eGrupoChequeo
        Pilotes
        Dado
    End Enum

    Public Class ChequeoCD
        Public Property Nombre As String = ""
        Public Property Grupo As eGrupoChequeo
        Public Property CD As Double
    End Class

    ''' <summary>Todos los C/D del apoyo, incluidos los 0 (no aplica).</summary>
    Public Function Todos(d As Dado) As List(Of ChequeoCD)
        Dim l As New List(Of ChequeoCD)
        If d Is Nothing Then Return l
        Dim p = Sub(nombre As String, cd As Double) l.Add(New ChequeoCD With {.Nombre = nombre, .Grupo = eGrupoChequeo.Pilotes, .CD = cd})
        Dim k = Sub(nombre As String, cd As Double) l.Add(New ChequeoCD With {.Nombre = nombre, .Grupo = eGrupoChequeo.Dado, .CD = cd})
        p("Compresión geotécnica", d.CD_Compresion)
        p("Tracción geotécnica", d.CD_Traccion)
        p("Compresión estructural", d.CD_Compresion_Estructural)
        p("Tracción estructural", d.CD_Traccion_Estructural)
        p("Lateral geotécnico", d.CD_Lateral)
        p("Cortante en el pilote", d.CD_Cortante_Pilote)
        p("Flexo-compresión del pilote", d.CD_FlexoCompresion)
        k("STM puntal", d.CD_STM_Puntal)
        k("STM nodo", d.CD_STM_Nodo)
        k("STM tensor X", d.CD_STM_Tensor_X)
        k("STM tensor Y", d.CD_STM_Tensor_Y)
        k("Punzonamiento", d.CD_Punzonamiento)
        k("Cuantía mínima", d.CD_Cuantia_Minima)
        k("Desarrollo tensor X", d.CD_LD_Tensor_X)
        k("Desarrollo tensor Y", d.CD_LD_Tensor_Y)
        k("Flexión dado combinado", d.CD_Flexion_Combinado)
        k("Cortante dado combinado", d.CD_Cortante_Combinado)
        k("Flexión por sección X", d.CD_Flexion_X)
        k("Flexión por sección Y", d.CD_Flexion_Y)
        k("Cortante 1 dir X", d.CD_Cortante_X)
        k("Cortante 1 dir Y", d.CD_Cortante_Y)
        k("Punzonamiento por pilote", d.CD_Punz_Pilote)
        Return l
    End Function

    ''' <summary>Los C/D que aplican (> 0), opcionalmente de un grupo.</summary>
    Public Function Activos(d As Dado, Optional grupo As eGrupoChequeo? = Nothing) As List(Of ChequeoCD)
        Return Todos(d).Where(Function(c) c.CD > 0 AndAlso (Not grupo.HasValue OrElse c.Grupo = grupo.Value)).ToList()
    End Function

    ''' <summary>Menor C/D que aplica; 0 si ninguno aplica.</summary>
    Public Function PeorCD(d As Dado, Optional grupo As eGrupoChequeo? = Nothing) As Double
        Dim a = Activos(d, grupo)
        Return If(a.Count = 0, 0, a.Min(Function(c) c.CD))
    End Function

    ''' <summary>Nombre del chequeo con el menor C/D ("" si ninguno aplica).</summary>
    Public Function Gobernante(d As Dado) As String
        Dim a = Activos(d)
        If a.Count = 0 Then Return ""
        Return a.OrderBy(Function(c) c.CD).First().Nombre
    End Function

    ''' <summary>Algún C/D que aplica está por debajo del umbral.</summary>
    Public Function NoCumple(d As Dado) As Boolean
        Return Activos(d).Any(Function(c) c.CD < PiloteService.UMBRAL_CD)
    End Function

    ''' <summary>
    ''' Cumple: tiene tipo de dado, se calculó algo y todo C/D que aplica
    ''' alcanza el umbral. Un apoyo sin tipo o sin cálculo NO cuenta como
    ''' cumplido (antes el % de cumplimiento del VM sí los contaba).
    ''' </summary>
    Public Function Cumple(d As Dado) As Boolean
        If d Is Nothing OrElse String.IsNullOrEmpty(d.NombreTipoDado) Then Return False
        Dim a = Activos(d)
        Return a.Count > 0 AndAlso a.All(Function(c) c.CD >= PiloteService.UMBRAL_CD)
    End Function

    ''' <summary>Los chequeos que no cumplen, "Punzonamiento 0.72 · STM nodo 0.85".</summary>
    Public Function TextoNoCumplen(d As Dado) As String
        Return String.Join(" · ", Activos(d).Where(Function(c) c.CD < PiloteService.UMBRAL_CD).
                                            OrderBy(Function(c) c.CD).
                                            Select(Function(c) $"{c.Nombre} {c.CD:0.00}"))
    End Function

End Module
