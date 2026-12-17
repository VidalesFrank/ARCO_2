Imports System.Globalization
Imports System.Text.RegularExpressions

''' <summary>
''' Propone la familia de cada combinación leyendo su nombre (Pilas y Pilotes).
''' Es una PROPUESTA: el ingeniero la valida en FamiliasCombinacionesDialog.
'''
''' Reglas, sobre los coeficientes de la suma ("1.2CM+1.0OrtX+1.0CV"):
'''   hay término sísmico          → sísmica; si no, gravitacional
'''   CM = 1.0, gravedad ≤ 1.0 y
'''     sismo &lt; 1.0 (o sin sismo)  → servicio   (NSR-10 B.2.3: CM + 0.7E)
'''   CM ≥ 1.2, CM = 0.9 o
'''     cualquier otro &gt; 1.0       → diseño
'''   diseño con CM = 0.9          → además, tracción
''' Lo que no encaja (CM + 1.0E, envolventes, casos sueltos, nombres sin
''' fórmula) queda SIN proponer. El sufijo "(27_d)" no se usa: en los modelos de
''' la empresa también lo llevan las combinaciones de servicio.
''' </summary>
Public Module CombinacionesFamiliasService

    Private ReadOnly RxTermino As New Regex(
        "^(?<k>\d+(?:[.,]\d+)?)?\s*\*?\s*(?<lbl>[A-Za-z_][A-Za-z0-9_ ]*)$", RegexOptions.Compiled)
    Private ReadOnly RxSismo As New Regex(
        "^(ORT|SISMO|SIS|SPEC|SP|EQ|FHE|FH|S|E)[ _]?[XY]?\d*$", RegexOptions.IgnoreCase Or RegexOptions.Compiled)
    Private ReadOnly RxMuerta As New Regex(
        "^(CM|D|DL|DEAD|PP|SD|SDL|MUERTA|PERMANENTE)\d*$", RegexOptions.IgnoreCase Or RegexOptions.Compiled)

    Private Structure Coeficientes
        Public TieneMuerta As Boolean
        Public Muerta As Double
        Public MaxOtros As Double
        Public Sismo As Double
        Public TieneSismo As Boolean
        Public Terminos As Integer
    End Structure

    Private Function Leer(nombre As String) As Coeficientes
        Dim c As New Coeficientes
        If String.IsNullOrWhiteSpace(nombre) Then Return c
        ' Paréntesis: numeración "(27_d)", "(Max)", "(e=0.05)". " Max"/" Min" al final.
        Dim s = Regex.Replace(nombre, "\([^)]*\)", " ")
        s = Regex.Replace(s, "\s(Max|Min)\s*$", "", RegexOptions.IgnoreCase)
        For Each crudo In s.Split({"+"c, "-"c}, StringSplitOptions.RemoveEmptyEntries)
            Dim m = RxTermino.Match(crudo.Trim())
            If Not m.Success Then Continue For
            Dim k = 1.0
            If m.Groups("k").Success Then
                Double.TryParse(m.Groups("k").Value.Replace(","c, "."c), NumberStyles.Float,
                                CultureInfo.InvariantCulture, k)
            End If
            Dim lbl = m.Groups("lbl").Value.Trim()
            c.Terminos += 1
            If RxSismo.IsMatch(lbl) Then
                c.TieneSismo = True
                c.Sismo = Math.Max(c.Sismo, k)
            ElseIf RxMuerta.IsMatch(lbl) Then
                c.TieneMuerta = True
                c.Muerta = Math.Max(c.Muerta, k)
            Else
                c.MaxOtros = Math.Max(c.MaxOtros, k)
            End If
        Next
        Return c
    End Function

    ''' <summary>Familias propuestas para una combinación; vacía si el nombre no alcanza.</summary>
    Public Function Proponer(nombre As String) As List(Of eFamiliaCombo)
        Dim r As New List(Of eFamiliaCombo)
        Dim c = Leer(nombre)
        If Not c.TieneMuerta Then Return r
        Const tol As Double = 0.001

        Dim esDiseno = c.Muerta >= 1.2 - tol OrElse Math.Abs(c.Muerta - 0.9) < tol OrElse c.MaxOtros > 1.0 + tol
        Dim esServicio = Not esDiseno AndAlso Math.Abs(c.Muerta - 1.0) < tol AndAlso
                         (Not c.TieneSismo OrElse c.Sismo < 1.0 - tol)

        If esDiseno Then
            r.Add(If(c.TieneSismo, eFamiliaCombo.SismoDiseno, eFamiliaCombo.GravDiseno))
            If Math.Abs(c.Muerta - 0.9) < tol Then r.Add(eFamiliaCombo.Traccion)
        ElseIf esServicio Then
            r.Add(If(c.TieneSismo, eFamiliaCombo.SismoServicio, eFamiliaCombo.GravServicio))
        End If
        Return r
    End Function

    Public Function ProponerTodas(combos As IEnumerable(Of String)) As FamiliasCombinaciones
        Dim f As New FamiliasCombinaciones()
        If combos Is Nothing Then Return f
        For Each c In combos
            For Each fam In Proponer(c)
                f.De(fam).Add(c)
            Next
        Next
        Return f
    End Function

    ''' <summary>
    ''' Qué chequeos se quedan sin combinaciones con esta clasificación. Vacía =
    ''' todo se puede revisar.
    ''' </summary>
    Public Function Avisos(f As FamiliasCombinaciones) As List(Of String)
        Dim l As New List(Of String)
        If f Is Nothing Then Return l
        If f.GravServicio.Count = 0 Then l.Add("Sin gravitacionales de servicio: no se revisa el suelo en condición estática.")
        If f.SismoServicio.Count = 0 Then l.Add("Sin sísmicas de servicio: no se revisa el suelo en condición dinámica.")
        If f.GravDiseno.Count + f.SismoDiseno.Count = 0 Then
            l.Add("Sin combinaciones de diseño: no se revisan flexo-compresión, cortante ni dado.")
        End If
        If f.Traccion.Count = 0 Then l.Add("Sin combinaciones de tracción: no se revisa la tracción en las pilas.")
        Dim cruzadas = f.Servicio().Intersect(f.Diseno(), StringComparer.OrdinalIgnoreCase).ToList()
        If cruzadas.Count > 0 Then
            l.Add($"{cruzadas.Count} combinación(es) están a la vez en servicio y en diseño: {String.Join(", ", cruzadas.Take(3))}{If(cruzadas.Count > 3, "…", "")}")
        End If
        Return l
    End Function

End Module
