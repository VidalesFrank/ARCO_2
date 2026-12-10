Imports System.Data
Imports ARCO.LaboratorioEB

' ═══════════════════════════════════════════════════════════════════════════════
'  Irregularidad torsional en planta — NSR-10 Tabla A.3-6 (lectura PRELIMINAR)
'
'  Δmáx / Δprom por piso desde la tabla "Story Max Over Avg Displacements" que el
'  proyecto ya guarda (cTablasETABS.TablaDesplazPiso):
'      Δ = U(piso) − U(piso de abajo), de las columnas Maximum y Average.
'      > 1.2 → irregularidad torsional (1aP)   > 1.4 → torsional extrema (1bP)
'
'  · Solo cuentan los casos de sismo en la dirección que se revisa: con sismo en Y, el
'    promedio en X es casi cero y la relación no significa nada. Si ningún nombre se
'    reconoce, se usan los casos cuya dirección dominante es esa y que mueven el edificio
'    al menos la mitad que el mayor (así no entra la gravedad).
'  · Pisos con Δprom menor al 10 % del máximo del caso no se leen: cociente de casi ceros.
'  · En análisis espectral la diferencia de máximos modales es aproximada.
'  · Vale lo que valgan los casos: la norma exige incluir la torsión accidental.
' ═══════════════════════════════════════════════════════════════════════════════
Public Class TorsionPiso
    Public Property Piso As String
    Public Property Z As Double
    Public Property Relacion As Double
    Public Property Caso As String
End Class

Public NotInheritable Class MurosTorsionService
    Private Sub New()
    End Sub

    Public Const LIMITE_IRREGULAR As Double = 1.2
    Public Const LIMITE_EXTREMA As Double = 1.4
    Private Const FRACCION_DERIVA_MINIMA As Double = 0.1

    Private Class SerieDesplaz
        Public Caso As String
        Public Dirr As String
        Public Maxi As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
        Public Prom As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)

        Public Function Tope() As Double
            Return Prom.Values.DefaultIfEmpty(0).Max()
        End Function
    End Class

    ''' <summary>¿La tabla sirve para torsión? (piso, caso, dirección, Maximum y Average).</summary>
    Public Shared Function TablaUtil(dt As DataTable) As Boolean
        If dt Is Nothing OrElse dt.Rows.Count = 0 Then Return False
        Return DesplazamientosLab.Col(dt, "Story") >= 0 AndAlso DesplazamientosLab.Col(dt, "Direction") >= 0 AndAlso
               DesplazamientosLab.Col(dt, "Maximum") >= 0 AndAlso DesplazamientosLab.Col(dt, "Average", "Avg") >= 0 AndAlso ColCaso(dt) >= 0
    End Function

    Private Shared Function ColCaso(dt As DataTable) As Integer
        Return DesplazamientosLab.Col(dt, "Output Case", "OutputCase", "Load Case/Combo", "Load Case", "Load", "Combo")
    End Function

    ''' <summary>
    ''' Mayor Δmáx/Δprom de cada piso en la dirección ("X"/"Y"), de abajo hacia arriba. Vacío si la
    ''' tabla no trae Maximum y Average o no hay casos de sismo en esa dirección.
    ''' <paramref name="pisos"/> (opcional) limita a los pisos con muros y les pone la cota.
    ''' </summary>
    Public Shared Function PorPiso(dt As DataTable, dirr As String,
                                   Optional pisos As IList(Of MurosAlturaService.PisoAltura) = Nothing) As List(Of TorsionPiso)
        Dim res As New List(Of TorsionPiso)
        If Not TablaUtil(dt) Then Return res
        Dim orden As New List(Of String)          ' como viene de ETABS: de arriba hacia abajo
        Dim elegidas = SeriesDeSismo(LeerSeries(dt, orden), dirr)

        Dim mejor As New Dictionary(Of String, TorsionPiso)(StringComparer.OrdinalIgnoreCase)
        For Each s In elegidas
            Dim difMax As New Dictionary(Of String, Double), difProm As New Dictionary(Of String, Double)
            For i = 0 To orden.Count - 1
                Dim p = orden(i)
                If Not s.Maxi.ContainsKey(p) Then Continue For
                Dim uMaxAbajo As Double = 0, uPromAbajo As Double = 0
                If i + 1 < orden.Count Then
                    ' Sin el piso de abajo no hay deriva: no se inventa con uno más lejano.
                    If Not s.Maxi.ContainsKey(orden(i + 1)) Then Continue For
                    uMaxAbajo = s.Maxi(orden(i + 1))
                    uPromAbajo = s.Prom(orden(i + 1))
                End If
                difMax(p) = Math.Abs(s.Maxi(p) - uMaxAbajo)
                difProm(p) = Math.Abs(s.Prom(p) - uPromAbajo)
            Next
            If difProm.Count = 0 Then Continue For
            Dim umbral = difProm.Values.Max() * FRACCION_DERIVA_MINIMA
            If umbral <= 0 Then Continue For
            For Each kv In difProm
                If kv.Value < umbral Then Continue For
                Dim r = difMax(kv.Key) / kv.Value
                Dim previo As TorsionPiso = Nothing
                If Not mejor.TryGetValue(kv.Key, previo) OrElse r > previo.Relacion Then
                    mejor(kv.Key) = New TorsionPiso With {.Piso = kv.Key, .Relacion = r, .Caso = s.Caso}
                End If
            Next
        Next

        For i = orden.Count - 1 To 0 Step -1
            Dim nombre = orden(i)
            Dim t As TorsionPiso = Nothing
            If Not mejor.TryGetValue(nombre, t) Then Continue For
            t.Z = orden.Count - i
            If pisos IsNot Nothing AndAlso pisos.Count > 0 Then
                Dim pa = pisos.FirstOrDefault(Function(x) String.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
                If pa Is Nothing Then Continue For
                t.Z = pa.ZTop
            End If
            res.Add(t)
        Next
        Return res
    End Function

    ''' <summary>ETABS escribe "LinModEigen" / "LinModRitz" (E23) o "Modal…". "LinModHist" sí es un sismo en el tiempo.</summary>
    Private Shared Function EsModal(tipo As String) As Boolean
        Return {"Modal", "ModEigen", "ModRitz"}.Any(Function(x) tipo.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)
    End Function

    Private Shared Function LeerSeries(dt As DataTable, orden As List(Of String)) As List(Of SerieDesplaz)
        Dim cPiso = DesplazamientosLab.Col(dt, "Story"), cCaso = ColCaso(dt), cDir = DesplazamientosLab.Col(dt, "Direction")
        Dim cMax = DesplazamientosLab.Col(dt, "Maximum"), cProm = DesplazamientosLab.Col(dt, "Average", "Avg")
        Dim cTipo = DesplazamientosLab.Col(dt, "Case Type", "CaseType"), cPaso = DesplazamientosLab.Col(dt, "Step Type", "StepType")
        Dim cNum = DesplazamientosLab.Col(dt, "Step Number", "StepNumber", "Step Num")
        Dim vistos As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim d As New Dictionary(Of String, SerieDesplaz)(StringComparer.OrdinalIgnoreCase)
        For Each r As DataRow In dt.Rows
            Dim piso = DesplazamientosLab.Txt(r(cPiso)), caso = DesplazamientosLab.Txt(r(cCaso))
            If piso = "" OrElse caso = "" OrElse piso.Equals("Story", StringComparison.OrdinalIgnoreCase) Then Continue For
            If cTipo >= 0 AndAlso EsModal(DesplazamientosLab.Txt(r(cTipo))) Then Continue For
            Dim paso = If(cPaso >= 0, DesplazamientosLab.Txt(r(cPaso)), "")
            If paso.Equals("Mode", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim dirr = DesplazamientosLab.DirDe(DesplazamientosLab.Txt(r(cDir)))
            Dim vMax = Math.Abs(DesplazamientosLab.Num(r(cMax))), vProm = Math.Abs(DesplazamientosLab.Num(r(cProm)))
            If dirr Is Nothing OrElse Double.IsNaN(vMax) OrElse Double.IsNaN(vProm) Then Continue For
            If vistos.Add(piso) Then orden.Add(piso)
            ' Cada paso (Max / Min / número) es una deformada distinta: no se mezclan.
            Dim clave = caso & "|" & paso & "|" & If(cNum >= 0, DesplazamientosLab.Txt(r(cNum)), "") & "|" & dirr
            Dim s As SerieDesplaz = Nothing
            If Not d.TryGetValue(clave, s) Then
                s = New SerieDesplaz With {.Caso = caso, .Dirr = dirr}
                d(clave) = s
            End If
            If Not s.Maxi.ContainsKey(piso) Then
                s.Maxi(piso) = vMax
                s.Prom(piso) = vProm
            End If
        Next
        Return d.Values.ToList()
    End Function

    Private Shared Function SeriesDeSismo(series As List(Of SerieDesplaz), dirr As String) As List(Of SerieDesplaz)
        Dim objetivo = If(dirr = "Y", MuroCombinacionesCService.eSismoPrincipal.Y, MuroCombinacionesCService.eSismoPrincipal.X)
        Dim propias = series.Where(Function(s) s.Dirr = dirr).ToList()
        Dim porNombre = propias.Where(Function(s) MuroCombinacionesCService.ClasificarCombinacion(s.Caso) = objetivo).ToList()
        If porNombre.Count > 0 Then Return porNombre

        Dim candidatas As New List(Of SerieDesplaz)
        For Each s In propias
            If MuroCombinacionesCService.ClasificarCombinacion(s.Caso) <> MuroCombinacionesCService.eSismoPrincipal.Ninguno Then Continue For
            If s.Caso.IndexOf("env", StringComparison.OrdinalIgnoreCase) >= 0 Then Continue For     ' una envolvente mezcla deformadas
            Dim caso = s.Caso
            Dim otra = series.Where(Function(o) o.Dirr <> dirr AndAlso o.Caso.Equals(caso, StringComparison.OrdinalIgnoreCase)).
                              Select(Function(o) o.Tope()).DefaultIfEmpty(0).Max()
            If s.Tope() > otra Then candidatas.Add(s)
        Next
        If candidatas.Count = 0 Then Return candidatas
        Dim mayor = candidatas.Max(Function(s) s.Tope())
        Return candidatas.Where(Function(s) s.Tope() >= 0.5 * mayor).ToList()
    End Function

End Class
