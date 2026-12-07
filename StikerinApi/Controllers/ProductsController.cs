using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Payloads.Products;
using StikerinApi.Models.Responses.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

/// <summary>
/// Sample resource showing the Controller -> Service -> Repository (Dapper + stored procedure) flow.
/// Any authenticated user can read; only admins can write.
/// </summary>
[Route("api/v1/products")]
[Authorize(Roles = Roles.AdminOrUser)]
public class ProductsController : BaseController
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService, ILogger<ProductsController> logger)
        : base(logger)
    {
        _productService = productService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<ProductResponse> products = await _productService.GetAllAsync(cancellationToken);

            return OkResponse(products, ResponseMessages.Products.Retrieved);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            ProductResponse product = await _productService.GetByIdAsync(id, cancellationToken);

            return OkResponse(product, ResponseMessages.Products.RetrievedOne);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CreateProductPayload payload, CancellationToken cancellationToken)
    {
        try
        {
            ProductResponse product = await _productService.CreateAsync(payload, User.GetUserId(), cancellationToken);

            return CreatedResponse(product, ResponseMessages.Products.Created);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateProductPayload payload, CancellationToken cancellationToken)
    {
        try
        {
            ProductResponse product = await _productService.UpdateAsync(id, payload, User.GetUserId(), cancellationToken);

            return OkResponse(product, ResponseMessages.Products.Updated);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _productService.DeleteAsync(id, cancellationToken);

            return OkResponse(ResponseMessages.Products.Deleted);
        }
        catch (Exception exception)
        {
            return HandleException(exception);
        }
    }
}
