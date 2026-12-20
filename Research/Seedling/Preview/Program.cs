if (args.Length != PartialView.Inputs.Length)
{
    Console.WriteLine("Supply one value per field. A dash means unavailable.");
    Console.WriteLine(string.Join(" | ", PartialView.Inputs));
    return args.Length == 0 ? 0 : 2;
}
var result = PartialView.Apply(Array.ConvertAll(args, x => x == "-" ? null : x));
for (int i = 0; i < result.Length; i++)
    Console.WriteLine($"{PartialView.Outputs[i],-20} {result[i].Text ?? "[" + result[i].State + "]"}");
return 0;
