using Grasshopper.Kernel;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Resources;

namespace yunggh
{
    public class GatorTooth : GH_Component
    {
        /// <summary>
        /// Initializes a new instance of the GatorTooth class.
        /// </summary>
        public GatorTooth()
          : base("GatorTooth", "GTooth",
              "Create Surface based on source Surface and Cutting Surfaces",
              "yung gh", "Geometry")
        {
        }

        /// <summary>
        /// Registers all the input parameters for this component.
        /// </summary>
        protected override void RegisterInputParams(GH_Component.GH_InputParamManager pManager)
        {
            pManager.AddSurfaceParameter("Source", "S", "Surface to Adjust", GH_ParamAccess.item);
            pManager.AddSurfaceParameter("Bounding Surfaces", "B", "Cutting Surfaces", GH_ParamAccess.list);
        }

        /// <summary>
        /// Registers all the output parameters for this component.
        /// </summary>
        protected override void RegisterOutputParams(GH_Component.GH_OutputParamManager pManager)
        {
            pManager.AddSurfaceParameter("New Surface", "N", "Adjusted Surface", GH_ParamAccess.item);
            pManager.AddPointParameter("Vertices", "V", "Vertices of Adjusted Surface", GH_ParamAccess.list);
            pManager.AddPlaneParameter("Planes", "P", "Planes that bound Adjusted Surface", GH_ParamAccess.list);
        }

        /// <summary>
        /// This is the method that actually does the work.
        /// </summary>
        /// <param name="DA">The DA object is used to retrieve from inputs and store in outputs.</param>
        protected override void SolveInstance(IGH_DataAccess DA)
        {
            Surface source = null;
            List<Surface> bounds = new List<Surface>();
            DA.GetData<Surface>(0, ref source);
            DA.GetDataList<Surface>(1, bounds);
            var centers = bounds.Select(srf => SurfaceCenter(srf)).ToList();
            var planes = new List<Plane>();
            var sourceCenter = SurfaceCenter(source);
            Plane sourcePlane;
            if (!source.TryGetPlane(out sourcePlane))
            {
                return;
            }

            var angles = centers.Select(p => Vector3d.VectorAngle(sourcePlane.XAxis, p - sourceCenter, sourcePlane)).ToList();
            var orderedSurfaces = bounds.OrderBy(s => PlaneAngle(source, s)).ToList();
            var finalPoints = new List<Point3d>();
            for (var i = 0; i < orderedSurfaces.Count; i++)
            {
                var index1 = i;
                var index2 = (i + 1) % orderedSurfaces.Count;
                Plane planeA;
                Plane planeB;
                Surface surfaceA = orderedSurfaces[index1];
                Surface surfaceB = orderedSurfaces[index2];
                if (!surfaceA.TryGetPlane(out planeA)) continue;
                if (!surfaceB.TryGetPlane(out planeB)) continue;
                //if (sourcePlane.IsCoplanar(planeA))
                if (AreCoplanar(planeA, sourcePlane))
                {
                    var edges = surfaceA.ToBrep().Edges.ToList().Cast<Curve>().ToList();
                    edges = edges.OrderBy(e => e.ToNurbsCurve().PointAtNormalizedLength(0.5).DistanceTo(sourceCenter)).ToList();
                    var boundingEdge = edges.First();
                    var pointA = boundingEdge.PointAtEnd;
                    var pointB = boundingEdge.PointAtStart;
                    var pointC = pointA + sourcePlane.ZAxis;
                    planeA = Plane.CreateFromPoints(pointA, pointB, pointC);
                }
                //if (sourcePlane.IsCoplanar(planeB))
                if (AreCoplanar(planeB, sourcePlane))
                {
                    var edges = surfaceB.ToBrep().Edges.ToList();
                    edges = edges.OrderBy(e => e.ToNurbsCurve().PointAtNormalizedLength(0.5).DistanceTo(sourceCenter)).ToList();
                    var boundingEdge = edges.First();
                    var pointA = boundingEdge.PointAtEnd;
                    var pointB = boundingEdge.PointAtStart;
                    var pointC = pointA + sourcePlane.ZAxis;
                    planeB = Plane.CreateFromPoints(pointA, pointB, pointC);
                }
                Point3d intPoint;
                if (!Intersection.PlanePlanePlane(planeA, planeB, sourcePlane, out intPoint))
                {
                    continue;
                }
                planes.Add(planeA);
                finalPoints.Add(intPoint);
            }
            finalPoints.Add(finalPoints.First());
            DA.SetDataList(1, finalPoints);
            DA.SetDataList(2, planes);
            var polyline = new Polyline(finalPoints);
            var brepResults = Brep.CreatePlanarBreps(new List<Curve>() { polyline.ToNurbsCurve() }, DocumentTolerance());
            if (brepResults == null || brepResults.Count() != 1) return;
            DA.SetData(0, brepResults.First());
        }

        private bool AreCoplanar(Plane p1, Plane p2)
        {
            var distance = Math.Abs(p1.DistanceTo(p2.Origin));
            //if (distance > 0.3) return false;
            var normal1 = p1.ZAxis;
            normal1.Unitize();
            var normal2 = p2.ZAxis;
            normal2.Unitize();
            return (normal2 - normal1).Length < 0.2;
        }

        private double PlaneAngle(Surface source, Surface other)
        {
            var sourceCenter = SurfaceCenter(source);
            var sourcePlane = new Plane(sourceCenter, source.NormalAt(0.5, 0.5));
            var otherPlane = new Plane(SurfaceCenter(other), other.NormalAt(0.5, 0.5));
            var otherCenter = SurfaceCenter(other);
            var line = new Line(sourceCenter, otherCenter);
            var projectedLine = Curve.ProjectToPlane(line.ToNurbsCurve(), sourcePlane);
            var vector = projectedLine.PointAtEnd - projectedLine.PointAtStart;
            var angle = Vector3d.VectorAngle(sourcePlane.XAxis, vector, sourcePlane);
            return angle;
        }

        private Point3d SurfaceCenter(Surface srf)
        {
            var props = AreaMassProperties.Compute(srf);
            return props.Centroid;
        }

        /// <summary>
        /// Provides an Icon for the component.
        /// </summary>
        internal static System.Drawing.Bitmap yunggh
        {
            get
            {
                return Resource.yunggh;
            }
        }

        /// <summary>
        /// Gets the unique ID for this component. Do not change this ID after release.
        /// </summary>
        public override Guid ComponentGuid
        {
            get { return new Guid("C072D7A2-5EDF-4D4C-99D3-9260DC08CED2"); }
        }
    }
}